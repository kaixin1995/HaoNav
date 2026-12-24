using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace HaoNav;

/// <summary>
/// 高性能同源网站图标缓存代理（内存 + App_Data/favicons 磁盘持久化 + 负缓存 + SSRF 防护）：
/// - 成功图标：缓存 30 天（内存 + 磁盘），浏览器端 Cache-Control 7 天，秒开且消除第三方 ORB/跨域延迟
/// - 失败图标（含内网/404/非图片）：记录 7 天负缓存，直接返回 204，前端立刻展示名称彩色徽标，绝不反复请求上游
/// - 单飞锁（per-host Semaphore）：同一域名并发请求只回源一次
/// </summary>
public sealed class IconCache
{
    private static readonly Regex SafeHostRegex = new(@"^[a-z0-9][a-z0-9.-]{0,252}[a-z0-9]$", RegexOptions.Compiled);
    private static readonly TimeSpan HitTtl = TimeSpan.FromDays(30);
    private static readonly TimeSpan MissTtl = TimeSpan.FromDays(7);
    private const int MaxIconBytes = 256 * 1024; // 单图标上限 256KB

    public sealed record IconEntry(bool Found, byte[] Data, string ContentType, DateTimeOffset ExpiresAt);

    private readonly string _cacheDir;
    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, IconEntry> _mem = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public IconCache()
    {
        _cacheDir = Path.Combine(AppContext.BaseDirectory, "App_Data", "favicons");
        Directory.CreateDirectory(_cacheDir);
        _http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(4),
            ConnectCallback = SafeConnectAsync,
        })
        {
            Timeout = TimeSpan.FromSeconds(6),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
    }

    public async Task<IconEntry> GetAsync(string rawHost, string iconApiTemplate)
    {
        var host = (rawHost ?? "").Trim().ToLowerInvariant();
        if (!IsValidPublicHost(host))
            return new IconEntry(false, Array.Empty<byte>(), "", DateTimeOffset.UtcNow.Add(MissTtl));

        var now = DateTimeOffset.UtcNow;
        if (_mem.TryGetValue(host, out var memHit) && memHit.ExpiresAt > now)
            return memHit;

        // 先查磁盘持久化缓存（重启后依然零回源）
        var diskHit = TryReadDisk(host, now);
        if (diskHit != null)
        {
            _mem[host] = diskHit;
            return diskHit;
        }

        // 单飞锁：避免首屏同域名并发穿透
        var gate = _locks.GetOrAdd(host, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            now = DateTimeOffset.UtcNow;
            if (_mem.TryGetValue(host, out memHit) && memHit.ExpiresAt > now)
                return memHit;

            diskHit = TryReadDisk(host, now);
            if (diskHit != null)
            {
                _mem[host] = diskHit;
                return diskHit;
            }

            var fetched = await FetchFromUpstreamAsync(host, iconApiTemplate);
            var entry = fetched != null
                ? new IconEntry(true, fetched.Value.bytes, fetched.Value.contentType, now.Add(HitTtl))
                : new IconEntry(false, Array.Empty<byte>(), "", now.Add(MissTtl));

            // 限制内存条目数防止极端情况内存增长，磁盘始终完整保留
            if (_mem.Count > 1500) _mem.Clear();
            _mem[host] = entry;
            TryWriteDisk(host, entry);
            return entry;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<(byte[] bytes, string contentType)?> FetchFromUpstreamAsync(string host, string iconApiTemplate)
    {
        var candidates = new List<string>();
        var tpl = string.IsNullOrWhiteSpace(iconApiTemplate)
            ? "https://favicon.im/{host}?larger=true"
            : iconApiTemplate.Trim();
        var primary = tpl.Replace("{host}", Uri.EscapeDataString(host), StringComparison.OrdinalIgnoreCase);
        if (primary.Contains("favicon.im/", StringComparison.OrdinalIgnoreCase) && !primary.Contains("throw-error-on-404", StringComparison.OrdinalIgnoreCase))
            primary += (primary.Contains('?') ? "&" : "?") + "throw-error-on-404=true";
        candidates.Add(primary);
        // 备用：直接拉取目标站根目录 favicon.ico（经 SafeConnectAsync SSRF 校验）
        candidates.Add($"https://{host}/favicon.ico");

        foreach (var candidate in candidates)
        {
            var res = await TryDownloadImageAsync(candidate);
            if (res != null) return res;
        }
        return null;
    }

    private async Task<(byte[] bytes, string contentType)?> TryDownloadImageAsync(string url)
    {
        if (!SecurityGuard.IsSafeHttpUrl(url, out var cur) || cur == null) return null;
        try
        {
            for (var hop = 0; hop < 4; hop++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, cur);
                req.Headers.Accept.TryParseAdd("image/avif,image/webp,image/png,image/svg+xml,image/x-icon,image/*;q=0.8");
                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
                int code = (int)resp.StatusCode;
                if (code is >= 300 and < 400 && resp.Headers.Location != null)
                {
                    var next = resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(cur, resp.Headers.Location);
                    if (!SecurityGuard.IsSafeHttpUrl(next.ToString(), out var safeNext) || safeNext == null) return null;
                    cur = safeNext;
                    continue;
                }
                if (code != 200) return null;

                var ct = resp.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? "";
                if (!ct.StartsWith("image/") && ct != "application/octet-stream") return null;

                await using var stream = await resp.Content.ReadAsStreamAsync();
                using var ms = new MemoryStream();
                var buf = new byte[8192];
                int read;
                while ((read = await stream.ReadAsync(buf)) > 0)
                {
                    if (ms.Length + read > MaxIconBytes) return null;
                    ms.Write(buf, 0, read);
                }
                var bytes = ms.ToArray();
                if (bytes.Length < 40) return null; // 过滤 1x1 像素或空文件

                // 识别实际 MIME 并过滤 favicon.im 灰色默认 "f" 占位 SVG
                var resolvedCt = DetectImageContentType(bytes, ct);
                if (string.IsNullOrEmpty(resolvedCt)) return null;
                if (resolvedCt == "image/svg+xml")
                {
                    var svg = System.Text.Encoding.UTF8.GetString(bytes);
                    if (svg.Contains("fill=\"#808080\"") && svg.Contains(">f</text>")) return null;
                    if (svg.Contains("<script", StringComparison.OrdinalIgnoreCase)) return null; // 杜绝 SVG 内嵌脚本
                }
                return (bytes, resolvedCt);
            }
        }
        catch { }
        return null;
    }

    private static string DetectImageContentType(byte[] b, string headerCt)
    {
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 6 && b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46) return "image/gif";
        if (b.Length >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46 && b[8] == 0x57 && b[9] == 0x45) return "image/webp";
        if (b.Length >= 4 && b[0] == 0x00 && b[1] == 0x00 && b[2] == 0x01 && b[3] == 0x00) return "image/x-icon";
        if (headerCt == "image/svg+xml" || (b.Length >= 5 && System.Text.Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 128)).Contains("<svg", StringComparison.OrdinalIgnoreCase)))
            return "image/svg+xml";
        if (headerCt.StartsWith("image/")) return headerCt;
        return "";
    }

    private static bool IsValidPublicHost(string host)
    {
        if (string.IsNullOrEmpty(host) || host.Length > 253) return false;
        if (host.Contains("..") || host.Contains('/') || host.Contains('\\')) return false;
        if (IPAddress.TryParse(host.Trim('[', ']'), out var ip))
            return !SecurityGuard.IsBlockedIp(ip);
        if (!host.Contains('.') || host.EndsWith(".local") || host.EndsWith(".lan") || host.EndsWith(".internal") || host.EndsWith(".home"))
            return false;
        return SafeHostRegex.IsMatch(host);
    }

    private string SafeFileKey(string host) => Regex.Replace(host, @"[^a-z0-9.-]", "_");

    private IconEntry? TryReadDisk(string host, DateTimeOffset now)
    {
        try
        {
            var key = SafeFileKey(host);
            var missPath = Path.Combine(_cacheDir, key + ".miss");
            if (File.Exists(missPath))
            {
                var age = now - File.GetLastWriteTimeUtc(missPath);
                if (age < MissTtl) return new IconEntry(false, Array.Empty<byte>(), "", now.Add(MissTtl - age));
                File.Delete(missPath);
            }
            var metaPath = Path.Combine(_cacheDir, key + ".meta");
            var binPath = Path.Combine(_cacheDir, key + ".bin");
            if (File.Exists(metaPath) && File.Exists(binPath))
            {
                var age = now - File.GetLastWriteTimeUtc(binPath);
                if (age < HitTtl)
                {
                    var ct = File.ReadAllText(metaPath).Trim();
                    var data = File.ReadAllBytes(binPath);
                    if (data.Length > 0 && !string.IsNullOrEmpty(ct))
                        return new IconEntry(true, data, ct, now.Add(HitTtl - age));
                }
            }
        }
        catch { }
        return null;
    }

    private void TryWriteDisk(string host, IconEntry entry)
    {
        try
        {
            var key = SafeFileKey(host);
            var missPath = Path.Combine(_cacheDir, key + ".miss");
            var metaPath = Path.Combine(_cacheDir, key + ".meta");
            var binPath = Path.Combine(_cacheDir, key + ".bin");
            if (entry.Found)
            {
                if (File.Exists(missPath)) File.Delete(missPath);
                File.WriteAllBytes(binPath, entry.Data);
                File.WriteAllText(metaPath, entry.ContentType);
            }
            else
            {
                File.WriteAllText(missPath, "0");
            }
        }
        catch { }
    }

    private static async ValueTask<Stream> SafeConnectAsync(SocketsHttpConnectionContext ctx, CancellationToken ct)
    {
        var host = ctx.DnsEndPoint.Host;
        var addrs = IPAddress.TryParse(host, out var literal)
            ? new[] { literal }
            : await Dns.GetHostAddressesAsync(host, ct);

        if (addrs.Length == 0) throw new HttpRequestException("DNS 解析失败");
        foreach (var ip in addrs)
        {
            if (SecurityGuard.IsBlockedIp(ip))
                throw new HttpRequestException("内网地址已拦截");
        }

        Exception? lastErr = null;
        foreach (var ip in addrs)
        {
            var socket = new Socket(ip.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(new IPEndPoint(ip, ctx.DnsEndPoint.Port), ct);
                return new NetworkStream(socket, ownsSocket: true);
            }
            catch (Exception ex)
            {
                socket.Dispose();
                lastErr = ex;
            }
        }
        throw lastErr ?? new HttpRequestException("TCP 连接失败");
    }
}
