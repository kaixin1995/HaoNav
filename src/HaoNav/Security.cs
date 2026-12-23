using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace HaoNav;

/// <summary>
/// 外网安全防线：
/// 1. 登录防爆破（失败次数统计 + 15 分钟 IP 锁定）与全局滑动窗口限流
/// 2. 可信反向代理 IP 提取（仅当直连来自本机或 HAONAV_TRUST_PROXY=1 时信任转发头，防 IP 伪造绕过限流）
/// 3. SSRF 防护（拦截回环/私网/链路本地/CGNAT/云元数据 IPv4 & IPv6）
/// 4. 严格 HTTP/HTTPS URL 校验（杜绝 javascript:/data: 存储型 XSS）
/// </summary>
public sealed class SecurityGuard
{
    private static readonly Regex UsernameRegex = new(@"^[a-zA-Z0-9_.-]{3,32}$", RegexOptions.Compiled);
    private readonly bool _trustProxy = Environment.GetEnvironmentVariable("HAONAV_TRUST_PROXY") == "1";

    private sealed class RateWindow
    {
        public readonly Lock Sync = new();
        public readonly Queue<long> Hits = new();
        public long LastSeen;
    }

    private sealed class LoginTracker
    {
        public readonly Lock Sync = new();
        public int Failures;
        public long LockUntilSec;
        public long LastAttemptSec;
    }

    private readonly ConcurrentDictionary<string, RateWindow> _windows = new();
    private readonly ConcurrentDictionary<string, LoginTracker> _loginTrackers = new();
    private long _lastPruneSec = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private long _blockedLoginCount;
    private long _rateLimitedCount;

    public string LastLoginIp { get; private set; } = "";
    public string LastLoginTime { get; private set; } = "";
    public long BlockedLoginCount => Interlocked.Read(ref _blockedLoginCount);
    public long RateLimitedCount => Interlocked.Read(ref _rateLimitedCount);

    public string GetClientIp(HttpContext ctx)
    {
        var remote = ctx.Connection.RemoteIpAddress;
        var remoteStr = remote?.ToString() ?? "unknown";
        var fromLoopback = remote != null && IPAddress.IsLoopback(remote);
        if (_trustProxy || fromLoopback)
        {
            if (ctx.Request.Headers.TryGetValue("CF-Connecting-IP", out var cf) && IPAddress.TryParse(cf.ToString().Trim(), out var cfIp))
                return cfIp.ToString();
            if (ctx.Request.Headers.TryGetValue("X-Real-IP", out var xr) && IPAddress.TryParse(xr.ToString().Trim(), out var xrIp))
                return xrIp.ToString();
            if (ctx.Request.Headers.TryGetValue("X-Forwarded-For", out var xff))
            {
                var first = xff.ToString().Split(',')[0].Trim();
                if (IPAddress.TryParse(first, out var fIp)) return fIp.ToString();
            }
        }
        return remoteStr;
    }

    public bool IsHttpsRequest(HttpContext ctx)
    {
        if (ctx.Request.IsHttps) return true;
        var remote = ctx.Connection.RemoteIpAddress;
        if ((_trustProxy || (remote != null && IPAddress.IsLoopback(remote))) &&
            ctx.Request.Headers.TryGetValue("X-Forwarded-Proto", out var proto) &&
            proto.ToString().Equals("https", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }

    /// <summary>滑动窗口限流：在 windowSeconds 秒内最多允许 limit 次请求</summary>
    public bool AllowRate(string bucket, string ip, int limit, int windowSeconds)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        MaybePrune(now);
        var key = $"{bucket}:{ip}";
        var w = _windows.GetOrAdd(key, _ => new RateWindow());
        lock (w.Sync)
        {
            w.LastSeen = now;
            var cutoff = now - windowSeconds;
            while (w.Hits.Count > 0 && w.Hits.Peek() <= cutoff) w.Hits.Dequeue();
            if (w.Hits.Count >= limit)
            {
                Interlocked.Increment(ref _rateLimitedCount);
                return false;
            }
            w.Hits.Enqueue(now);
            return true;
        }
    }

    /// <summary>检查 IP 是否处于登录锁定状态；返回剩余锁定秒数（0=未锁定）</summary>
    public long CheckLoginLockout(string ip)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (_loginTrackers.TryGetValue(ip, out var t))
        {
            lock (t.Sync)
            {
                if (t.LockUntilSec > now) return t.LockUntilSec - now;
                if (t.LockUntilSec > 0 && t.LockUntilSec <= now)
                {
                    t.Failures = 0;
                    t.LockUntilSec = 0;
                }
            }
        }
        return 0;
    }

    /// <summary>记录一次登录失败：连续 5 次锁定 15 分钟</summary>
    public (int remainingAttempts, long lockedSeconds) RecordLoginFailure(string ip)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Interlocked.Increment(ref _blockedLoginCount);
        var t = _loginTrackers.GetOrAdd(ip, _ => new LoginTracker());
        lock (t.Sync)
        {
            if (now - t.LastAttemptSec > 900) t.Failures = 0;
            t.LastAttemptSec = now;
            t.Failures++;
            if (t.Failures >= 5)
            {
                t.LockUntilSec = now + 900; // 锁定 15 分钟
                return (0, 900);
            }
            return (5 - t.Failures, 0);
        }
    }

    public void RecordLoginSuccess(string ip)
    {
        _loginTrackers.TryRemove(ip, out _);
        LastLoginIp = ip;
        LastLoginTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
    }

    private void MaybePrune(long now)
    {
        var prev = Interlocked.Read(ref _lastPruneSec);
        if (now - prev < 300) return;
        if (Interlocked.CompareExchange(ref _lastPruneSec, now, prev) != prev) return;
        foreach (var kv in _windows)
            if (now - kv.Value.LastSeen > 600) _windows.TryRemove(kv.Key, out _);
        foreach (var kv in _loginTrackers)
            if (now - kv.Value.LastAttemptSec > 1800 && kv.Value.LockUntilSec < now) _loginTrackers.TryRemove(kv.Key, out _);
    }

    public static bool IsValidUsername(string? username) =>
        !string.IsNullOrWhiteSpace(username) && UsernameRegex.IsMatch(username.Trim());

    /// <summary>仅允许 http / https 绝对 URL，彻底拦截 javascript: / data: / file: 等危险协议</summary>
    public static bool IsSafeHttpUrl(string? url, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(url)) return false;
        var trimmed = url.Trim();
        if (trimmed.Length > 2048) return false;
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed)) return false;
        if (!parsed.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
            !parsed.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
            return false;
        uri = parsed;
        return true;
    }

    /// <summary>允许空字符串、站内相对路径 (/...) 或安全的 http/https URL（用于 Logo/横幅/自定义图标）</summary>
    public static bool IsSafeAssetUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        var t = url.Trim();
        if (t.StartsWith('/') && !t.StartsWith("//") && !t.Contains('\r') && !t.Contains('\n') && !t.Contains('"') && !t.Contains('\''))
            return true;
        return IsSafeHttpUrl(t, out _) && !t.Contains('"') && !t.Contains('\'') && !t.Contains(')') && !t.Contains('(');
    }

    /// <summary>SSRF 防护：判断目标 IP 是否属于禁止服务器端探测的私网/回环/保留地址</summary>
    public static bool IsBlockedIp(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip) || IPAddress.Any.Equals(ip) || IPAddress.IPv6Any.Equals(ip)) return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = ip.GetAddressBytes();
            if (b[0] == 0) return true;                                  // 0.0.0.0/8
            if (b[0] == 10) return true;                                 // 10.0.0.0/8
            if (b[0] == 127) return true;                                // 127.0.0.0/8
            if (b[0] == 169 && b[1] == 254) return true;                 // 169.254.0.0/16 (含云元数据)
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;    // 172.16.0.0/12
            if (b[0] == 192 && b[1] == 168) return true;                 // 192.168.0.0/16
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;   // 100.64.0.0/10 (CGNAT)
            if (b[0] == 192 && b[1] == 0 && b[2] == 0) return true;      // 192.0.0.0/24
            if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return true;  // 198.18.0.0/15
            if (b[0] >= 224) return true;                                // Multicast & Reserved
            return false;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast || ip.IsIPv6Teredo) return true;
            var b = ip.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return true;                      // fc00::/7 Unique Local
            return false;
        }

        return true;
    }
}
