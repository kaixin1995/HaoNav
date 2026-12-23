using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace HaoNav;

/// <summary>检测结果行</summary>
public sealed class CheckResultRow
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    /// <summary>1=正常 2=失效 3=超时</summary>
    public int Status { get; set; }
    public int Code { get; set; }
    public int Ms { get; set; }
    public string Note { get; set; } = "";
}

/// <summary>
/// 批量 HTTP 失效检测（防 SSRF 加固 + 线程安全快照 + AOT 兼容）：
/// - ConnectCallback 在 TCP 建连前校验解析出的全部 IP，彻底阻止内网/回环/云元数据探测及 DNS 重绑定
/// - 手动跟踪最多 5 次重定向，每一跳均校验 http/https 协议与公网目标
/// </summary>
public sealed class LinkChecker
{
    public sealed class Job
    {
        public string Id { get; set; } = "";
        public string State { get; set; } = "running"; // running / done
        public int Total { get; set; }
        public int Done { get; set; }
        public List<CheckResultRow> Results { get; } = new();
        public DateTimeOffset StartedAt { get; set; }
    }

    private sealed class SsrfBlockedException(string reason) : Exception(reason);

    private readonly ConcurrentDictionary<string, Job> _jobs = new();
    private readonly HttpClient _http;
    private readonly NavDb _db;
    private readonly NavCache _cache;

    public LinkChecker(NavDb db, NavCache cache)
    {
        _db = db;
        _cache = cache;
        _http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            UseProxy = false, // 禁用系统本地代理（避免代理回环 127.0.0.1 被 SSRF 回调拦截）
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromSeconds(8),
            ConnectCallback = SafeConnectAsync,
        })
        {
            Timeout = TimeSpan.FromSeconds(12),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        _http.DefaultRequestHeaders.Accept.ParseAdd("*/*");
    }

    private static readonly System.Text.RegularExpressions.Regex TitleRegex = new(
        @"<title[^>]*>([\s\S]*?)</title>", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex DescRegex1 = new(
        @"<meta[^>]+name=[""']description[""'][^>]+content=[""']([^""']*)[""']", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
    private static readonly System.Text.RegularExpressions.Regex DescRegex2 = new(
        @"<meta[^>]+content=[""']([^""']*)[""'][^>]+name=[""']description[""']", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>SSRF 安全抓取公开网页标题和描述（最多读取 64KB，最多 3 跳重定向）</summary>
    public async Task<PageMeta?> FetchMetaAsync(string rawUrl)
    {
        if (!SecurityGuard.IsSafeHttpUrl(rawUrl, out var cur) || cur == null) return null;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            for (var hop = 0; hop < 4; hop++)
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, cur);
                req.Headers.Accept.TryParseAdd("text/html,application/xhtml+xml,*/*;q=0.8");
                req.Headers.AcceptLanguage.TryParseAdd("zh-CN,zh;q=0.9,en;q=0.8");
                using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                int code = (int)resp.StatusCode;
                if (code is >= 300 and < 400 && resp.Headers.Location != null)
                {
                    var next = resp.Headers.Location.IsAbsoluteUri ? resp.Headers.Location : new Uri(cur, resp.Headers.Location);
                    if (!SecurityGuard.IsSafeHttpUrl(next.ToString(), out var safeNext) || safeNext == null) return null;
                    cur = safeNext;
                    continue;
                }
                if (code >= 400) return null;
                await using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
                var buf = new byte[65536];
                var total = 0;
                while (total < buf.Length)
                {
                    var n = await stream.ReadAsync(buf.AsMemory(total, buf.Length - total), cts.Token);
                    if (n <= 0) break;
                    total += n;
                }
                var html = System.Text.Encoding.UTF8.GetString(buf, 0, total);
                var tm = TitleRegex.Match(html);
                var dm = DescRegex1.Match(html);
                if (!dm.Success) dm = DescRegex2.Match(html);
                var title = tm.Success ? System.Net.WebUtility.HtmlDecode(tm.Groups[1].Value).Replace("\r", " ").Replace("\n", " ").Trim() : "";
                var desc = dm.Success ? System.Net.WebUtility.HtmlDecode(dm.Groups[1].Value).Replace("\r", " ").Replace("\n", " ").Trim() : "";
                if (title.Length > 80) title = title[..80];
                if (desc.Length > 180) desc = desc[..180];
                return new PageMeta { Title = title, Description = desc };
            }
        }
        catch { }
        return null;
    }

    private static async ValueTask<Stream> SafeConnectAsync(SocketsHttpConnectionContext ctx, CancellationToken ct)
    {
        var host = ctx.DnsEndPoint.Host;
        IPAddress[] addrs;
        if (IPAddress.TryParse(host, out var literal))
            addrs = new[] { literal };
        else
            addrs = await Dns.GetHostAddressesAsync(host, ct);

        if (addrs.Length == 0) throw new HttpRequestException("无法解析域名");

        // 只要解析出任意被禁止的内网/保留 IP，一律拦截（防止双 A 记录绕过）
        foreach (var ip in addrs)
        {
            if (SecurityGuard.IsBlockedIp(ip))
                throw new SsrfBlockedException("内网/保留地址已安全跳过");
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

    public CheckJobSnapshot Start(List<int>? ids, int spaceId, int fid, bool deadOnly)
    {
        PruneOldJobs();
        if (ids is { Count: > 2000 }) ids = ids.Take(2000).ToList();
        var targets = _db.CheckTargets(ids, spaceId, fid, deadOnly);
        var job = new Job { Id = Guid.NewGuid().ToString("N")[..12], Total = targets.Count, StartedAt = DateTimeOffset.UtcNow };
        _jobs[job.Id] = job;
        if (targets.Count == 0) { job.State = "done"; return Snapshot(job); }

        _ = Task.Run(async () =>
        {
            using var gate = new SemaphoreSlim(16);
            var tasks = targets.Select(async t =>
            {
                await gate.WaitAsync();
                try
                {
                    var (status, code, ms, note) = await CheckOne(t.Url);
                    lock (job.Results)
                    {
                        job.Results.Add(new CheckResultRow { Id = t.Id, Url = t.Url, Status = status, Code = code, Ms = ms, Note = note });
                        job.Done++;
                    }
                    if (status > 0) _db.UpdateCheck(t.Id, status, code, ms);
                }
                finally { gate.Release(); }
            }).ToArray();
            await Task.WhenAll(tasks);
            lock (job.Results) job.State = "done";
            _cache.InvalidateData();
        });

        return Snapshot(job);
    }

    public CheckJobSnapshot? Get(string id) => _jobs.TryGetValue(id, out var j) ? Snapshot(j) : null;

    private static CheckJobSnapshot Snapshot(Job job)
    {
        lock (job.Results)
        {
            return new CheckJobSnapshot
            {
                Id = job.Id,
                State = job.State,
                Total = job.Total,
                Done = job.Done,
                StartedAt = job.StartedAt,
                Results = new List<CheckResultRow>(job.Results),
            };
        }
    }

    private void PruneOldJobs()
    {
        var cutoff = DateTimeOffset.UtcNow.AddHours(-1);
        foreach (var kv in _jobs)
            if (kv.Value.State == "done" && kv.Value.StartedAt < cutoff)
                _jobs.TryRemove(kv.Key, out _);
    }

    /// <summary>HEAD 优先，405/501 时回退 GET；手动安全跟踪最多 5 次重定向；2xx/3xx/401/403/429 视为存活</summary>
    private async Task<(int status, int code, int ms, string note)> CheckOne(string url)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (!SecurityGuard.IsSafeHttpUrl(url, out var current) || current == null)
                return (2, 0, 0, "非法协议");

            var code = await ProbeWithSafeRedirects(current, HttpMethod.Head);
            if (code is 405 or 501)
                code = await ProbeWithSafeRedirects(current, HttpMethod.Get);

            sw.Stop();
            var ok = code < 400 || code is 401 or 403 or 429;
            return (ok ? 1 : 2, code, (int)sw.ElapsedMilliseconds, ok ? "" : $"HTTP {code}");
        }
        catch (SsrfBlockedException ex)
        {
            sw.Stop();
            return (0, 0, (int)sw.ElapsedMilliseconds, ex.Message);
        }
        catch (TaskCanceledException)
        {
            sw.Stop();
            return (3, 0, (int)sw.ElapsedMilliseconds, "超时");
        }
        catch (HttpRequestException ex)
        {
            sw.Stop();
            if (ex.InnerException is SsrfBlockedException sb)
                return (0, 0, (int)sw.ElapsedMilliseconds, sb.Message);
            return (2, 0, (int)sw.ElapsedMilliseconds, ex.Message.Length > 80 ? ex.Message[..80] : ex.Message);
        }
        catch (Exception ex)
        {
            sw.Stop();
            return (2, 0, (int)sw.ElapsedMilliseconds, ex.GetType().Name);
        }
    }

    private async Task<int> ProbeWithSafeRedirects(Uri target, HttpMethod method)
    {
        var cur = target;
        for (var hop = 0; hop < 5; hop++)
        {
            using var req = new HttpRequestMessage(method, cur);
            using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            int code = (int)resp.StatusCode;
            if (code is >= 300 and < 400 && resp.Headers.Location != null)
            {
                var next = resp.Headers.Location.IsAbsoluteUri
                    ? resp.Headers.Location
                    : new Uri(cur, resp.Headers.Location);
                if (!SecurityGuard.IsSafeHttpUrl(next.ToString(), out var safeNext) || safeNext == null)
                    throw new SsrfBlockedException("重定向到非法协议已拦截");
                cur = safeNext;
                continue;
            }
            return code;
        }
        return 302;
    }
}
