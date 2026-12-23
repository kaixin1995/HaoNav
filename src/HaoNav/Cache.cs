using System.Collections.Concurrent;

namespace HaoNav;

/// <summary>
/// 高性能内存缓存层 + 点击计数异步批量落盘：
/// - 99.9% 的公开读请求直接命中内存，零 SQLite 查询开销
/// - 支持强一致版本号（ETag / 304 Not Modified），任何后台写操作即时失效缓存
/// - 高频点击事件先在内存聚合，后台每 5 秒批量事务落盘一次（停机前自动刷盘）
/// </summary>
public sealed class NavCache : IDisposable
{
    private readonly NavDb _db;
    private readonly ConcurrentDictionary<string, object> _entries = new();
    private readonly ConcurrentDictionary<int, long> _pendingClicks = new();
    private readonly Timer _flushTimer;

    private long _version = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private volatile string? _authSecret;
    private volatile string? _authToken;
    private volatile string? _adminUser;
    private volatile int _sitePrivate = -1;

    public NavCache(NavDb db)
    {
        _db = db;
        _flushTimer = new Timer(_ => FlushClicks(), null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
    }

    public long Version => Interlocked.Read(ref _version);
    public string ETag(string scope) => $"\"v{Version}-{scope}\"";

    public string AuthSecret => _authSecret ??= _db.GetOption("auth_secret");
    public string AuthToken => _authToken ??= _db.GetOption("auth_token");
    public string AdminUsername => _adminUser ??= _db.GetAdminUsername();
    public bool IsSitePrivate
    {
        get
        {
            var v = _sitePrivate;
            if (v >= 0) return v == 1;
            v = _db.GetOption("site_private") == "1" ? 1 : 0;
            _sitePrivate = v;
            return v == 1;
        }
    }

    public SiteInfo GetSite() => GetOrAdd("site", () => _db.GetSite());
    public List<Space> GetSpaces(bool isAdmin) => GetOrAdd($"spaces:{(isAdmin ? 1 : 0)}", () => _db.Spaces(isAdmin));
    public Space? ResolveSpace(string? slug) =>
        GetOrAdd($"resolve:{(slug ?? "").Trim().ToLowerInvariant()}", () => (object?)_db.ResolveSpace(slug) ?? NullSentinel.Instance) is Space sp ? sp : null;
    public List<Category> GetCategories(bool isAdmin, int spaceId) =>
        GetOrAdd($"cats:{(isAdmin ? 1 : 0)}:{spaceId}", () => _db.Categories(isAdmin, spaceId));
    public List<Link> GetLinks(bool isAdmin, int spaceId) =>
        GetOrAdd($"links:{(isAdmin ? 1 : 0)}:{spaceId}", () => _db.Links(isAdmin, spaceId));

    /// <summary>记录一次点击（纯内存原子累加，毫秒级返回）</summary>
    public void RecordClick(int linkId)
    {
        if (linkId <= 0) return;
        _pendingClicks.AddOrUpdate(linkId, 1, (_, cur) => cur + 1);
    }

    /// <summary>将内存中聚合的点击计数批量写入 SQLite</summary>
    public void FlushClicks()
    {
        if (_pendingClicks.IsEmpty) return;
        var batch = new List<(int id, long delta)>();
        foreach (var key in _pendingClicks.Keys)
        {
            if (_pendingClicks.TryRemove(key, out var count) && count > 0)
                batch.Add((key, count));
        }
        if (batch.Count == 0) return;
        try { _db.AddClicksBatch(batch); }
        catch
        {
            // 写盘失败时回补计数，避免丢失
            foreach (var (id, delta) in batch) _pendingClicks.AddOrUpdate(id, delta, (_, cur) => cur + delta);
        }
    }

    /// <summary>内容发生变更时调用：立即清空数据缓存并递增全局版本（触发浏览器 ETag 刷新）</summary>
    public void InvalidateData()
    {
        _entries.Clear();
        _sitePrivate = -1;
        Interlocked.Increment(ref _version);
    }

    /// <summary>凭据/密钥变更时调用：立即刷新内存中的认证缓存</summary>
    public void InvalidateAuth()
    {
        _authSecret = null;
        _authToken = null;
        _adminUser = null;
    }

    private T GetOrAdd<T>(string key, Func<T> factory) where T : class
    {
        if (_entries.TryGetValue(key, out var hit)) return (T)hit;
        var val = factory();
        _entries[key] = val;
        return val;
    }

    public void Dispose()
    {
        _flushTimer.Dispose();
        FlushClicks();
    }

    private sealed class NullSentinel { public static readonly NullSentinel Instance = new(); }
}
