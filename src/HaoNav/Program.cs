using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.ResponseCompression;

var builder = WebApplication.CreateSlimBuilder(args);

// Kestrel 安全与请求体大小上限加固（隐藏 Server 指纹，防超大包 OOM）
builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = 5 * 1024 * 1024; // 5MB 上限（足够大型书签 HTML 导入）
    o.Limits.MaxRequestHeadersTotalSize = 16 * 1024;
    o.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(60);
});

// Brotli + Gzip 全链路响应压缩（JSON / HTML / CSS / JS / SVG）
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "application/json", "image/svg+xml" });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.TypeInfoResolverChain.Insert(0, HaoNav.HaoNavJsonContext.Default));
builder.Services.AddSingleton<HaoNav.NavDb>();
builder.Services.AddSingleton<HaoNav.NavCache>();
builder.Services.AddSingleton<HaoNav.SecurityGuard>();
builder.Services.AddSingleton<HaoNav.LinkChecker>();
builder.Services.AddSingleton<HaoNav.WeatherService>();
builder.Services.AddSingleton<HaoNav.IconCache>();

// 监听地址优先级：--urls 参数 > HAONAV_URL 环境变量 > 默认 http://0.0.0.0:8600
var hasUrlsArg = args.Any(a => a.Equals("--urls", StringComparison.OrdinalIgnoreCase) || a.StartsWith("--urls=", StringComparison.OrdinalIgnoreCase));
if (!hasUrlsArg)
{
    builder.WebHost.UseUrls(Environment.GetEnvironmentVariable("HAONAV_URL") ?? "http://0.0.0.0:8600");
}

var app = builder.Build();
var db = app.Services.GetRequiredService<HaoNav.NavDb>();
var cache = app.Services.GetRequiredService<HaoNav.NavCache>();
var sec = app.Services.GetRequiredService<HaoNav.SecurityGuard>();
var checker = app.Services.GetRequiredService<HaoNav.LinkChecker>();
var weather = app.Services.GetRequiredService<HaoNav.WeatherService>();
var iconCache = app.Services.GetRequiredService<HaoNav.IconCache>();
var slugRegex = new Regex(@"^[a-z0-9][a-z0-9_-]{0,31}$", RegexOptions.Compiled);

// 停机前自动将内存点击计数刷盘
app.Lifetime.ApplicationStopping.Register(() => cache.FlushClicks());

// ============ 1. 压缩 + 全局安全响应头 + 分级 API 限流中间件 ============
app.UseResponseCompression();

app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=()";
    h["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' https: http: data:; font-src 'self' data:; connect-src 'self'; " +
        "frame-ancestors 'none'; base-uri 'self'; form-action 'self'";

    var path = ctx.Request.Path.Value ?? "";
    if (path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
    {
        var ip = sec.GetClientIp(ctx);
        // /api/icon/ 允许高并发（页面首次批量加载图标），其余 API 限流 240/分
        var isIconReq = path.StartsWith("/api/icon/", StringComparison.OrdinalIgnoreCase);
        if (!isIconReq && !sec.AllowRate("api", ip, 240, 60))
        {
            ctx.Response.StatusCode = 429;
            await ctx.Response.WriteAsJsonAsync(new HaoNav.ApiMessage { Code = 429, Msg = "请求过于频繁，请稍后再试" }, HaoNav.HaoNavJsonContext.Default.ApiMessage);
            return;
        }
        if (isIconReq && !sec.AllowRate("icon", ip, 1200, 60))
        {
            ctx.Response.StatusCode = 429;
            return;
        }
        if (path.StartsWith("/api/click/", StringComparison.OrdinalIgnoreCase) && !sec.AllowRate("click", ip, 40, 60))
        {
            ctx.Response.StatusCode = 429;
            await ctx.Response.WriteAsJsonAsync(new HaoNav.ApiMessage { Code = 429, Msg = "点击过快" }, HaoNav.HaoNavJsonContext.Default.ApiMessage);
            return;
        }
        if (path.Equals("/api/search", StringComparison.OrdinalIgnoreCase) && !sec.AllowRate("search", ip, 60, 60))
        {
            ctx.Response.StatusCode = 429;
            await ctx.Response.WriteAsJsonAsync(new HaoNav.ApiMessage { Code = 429, Msg = "搜索过于频繁，请稍后再试" }, HaoNav.HaoNavJsonContext.Default.ApiMessage);
            return;
        }
    }

    await next();
});

// ============ 2. 认证与响应辅助 ============
bool IsAdmin(HttpRequest req)
{
    if (req.Headers.TryGetValue(HaoNav.Auth.TokenHeader, out var t) && HaoNav.Auth.FixedEquals(t.ToString(), cache.AuthToken))
        return true;
    return HaoNav.Auth.ValidCookie(cache.AuthSecret, cache.AdminUsername, req.Cookies[HaoNav.Auth.CookieName]);
}

void IssueAuthCookie(HttpContext ctx, string username)
{
    var opt = new CookieOptions
    {
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        Secure = sec.IsHttpsRequest(ctx),
        MaxAge = TimeSpan.FromDays(7),
        Path = "/",
    };
    ctx.Response.Cookies.Append(HaoNav.Auth.CookieName, HaoNav.Auth.MakeCookieValue(cache.AuthSecret, username), opt);
}

IResult Msg(int code, string msg, object? data = null) =>
    Results.Json(new HaoNav.ApiMessage { Code = code, Msg = msg, Data = data }, HaoNav.HaoNavJsonContext.Default.ApiMessage);

/// <summary>支持 ETag + 304 Not Modified 的高性能缓存响应</summary>
IResult CachedMsg(HttpContext ctx, string scope, object data)
{
    var etag = cache.ETag(scope);
    ctx.Response.Headers["ETag"] = etag;
    ctx.Response.Headers["Cache-Control"] = "private, max-age=0, must-revalidate";
    if (ctx.Request.Headers.IfNoneMatch.ToString() == etag)
        return Results.StatusCode(StatusCodes.Status304NotModified);
    return Msg(0, "ok", data);
}

bool ValidLink(HaoNav.Link l, out string err)
{
    err = "";
    if (string.IsNullOrWhiteSpace(l.Title)) { err = "标题不能为空"; return false; }
    if (l.Title.Length > 120) { err = "标题长度不能超过 120 字"; return false; }
    if (!HaoNav.SecurityGuard.IsSafeAssetUrl(l.IconUrl)) { err = "自定义图标地址不合法（仅允许 http/https 或站内路径）"; return false; }
    var hasValid = HaoNav.SecurityGuard.IsSafeHttpUrl(l.Url, out _) ||
                   (l.Urls is { Count: > 0 } && l.Urls.Any(u => HaoNav.SecurityGuard.IsSafeHttpUrl(u.Url, out _)));
    if (!hasValid) { err = "至少需要一个合法的 http/https 网址"; return false; }
    return true;
}

bool ValidSpace(HaoNav.Space s, out string err)
{
    err = "";
    if (string.IsNullOrWhiteSpace(s.Name)) { err = "空间名称不能为空"; return false; }
    var slug = (s.Slug ?? "").Trim().ToLowerInvariant();
    if (!slugRegex.IsMatch(slug)) { err = "URL 标识仅支持小写字母、数字、中划线或下划线（1~32位）"; return false; }
    if (!HaoNav.SecurityGuard.IsSafeAssetUrl(s.Banner)) { err = "横幅地址不合法（仅允许 http/https 或站内路径）"; return false; }
    s.Slug = slug;
    return true;
}

// ============ 3. 公开接口（全内存缓存 + ETag/304） ============
app.MapGet("/api/site", (HttpContext ctx) => CachedMsg(ctx, "site", cache.GetSite()));

app.MapGet("/api/spaces", (HttpContext ctx) =>
{
    var admin = IsAdmin(ctx.Request);
    if (!admin && cache.IsSitePrivate) return Msg(0, "ok", new List<HaoNav.Space>());
    return CachedMsg(ctx, admin ? "sp-1" : "sp-0", cache.GetSpaces(admin));
});

app.MapGet("/api/categories", (HttpContext ctx, string? space = null) =>
{
    var admin = IsAdmin(ctx.Request);
    if (!admin && cache.IsSitePrivate) return Msg(0, "ok", new List<HaoNav.Category>());
    var sp = cache.ResolveSpace(space);
    if (sp == null) return Msg(404, "空间不存在");
    if (!admin && sp.Property > 0) return Msg(403, "私有空间，请先登录");
    if (admin && sp.Property == 2) return Msg(404, "空间已隐藏");
    return CachedMsg(ctx, $"cat-{(admin ? 1 : 0)}-{sp.Id}", cache.GetCategories(admin, sp.Id));
});

app.MapGet("/api/links", (HttpContext ctx, string? space = null, int fid = 0, string? kw = null) =>
{
    var admin = IsAdmin(ctx.Request);
    if (!admin && cache.IsSitePrivate) return Msg(0, "ok", new List<HaoNav.Link>());
    var sp = cache.ResolveSpace(space);
    if (sp == null) return Msg(404, "空间不存在");
    if (!admin && sp.Property > 0) return Msg(403, "私有空间，请先登录");
    if (admin && sp.Property == 2) return Msg(404, "空间已隐藏");
    // 无过滤参数时直接走全内存缓存 + ETag/304
    if (fid == 0 && string.IsNullOrEmpty(kw))
        return CachedMsg(ctx, $"lnk-{(admin ? 1 : 0)}-{sp.Id}", cache.GetLinks(admin, sp.Id));
    return Msg(0, "ok", db.Links(admin, sp.Id, fid, kw ?? ""));
});

app.MapGet("/api/search", (HttpRequest req, string? kw = null, int excludeSpace = 0) =>
{
    var admin = IsAdmin(req);
    if (!admin && cache.IsSitePrivate) return Msg(0, "ok", new List<HaoNav.GlobalSearchHit>());
    return Msg(0, "ok", db.GlobalSearch(admin, kw ?? "", excludeSpace));
});

// 点击计数：纯内存聚合，5 秒批量落盘，响应 < 1ms
app.MapPost("/api/click/{id:int}", (int id) => { cache.RecordClick(id); return Msg(0, "ok"); });

// ============ 4. 时钟/天气/同源图标缓存代理（强缓存） ============
app.MapGet("/api/icon/{host}", async (HttpContext ctx, string host) =>
{
    var entry = await iconCache.GetAsync(host, cache.GetSite().IconApi);
    if (!entry.Found)
    {
        // 负缓存：通知浏览器 24 小时内无需重查该无图标域名，前端立即显示名称彩色徽标
        ctx.Response.Headers["Cache-Control"] = "public, max-age=86400";
        return Results.StatusCode(StatusCodes.Status204NoContent);
    }
    ctx.Response.Headers["Cache-Control"] = "public, max-age=604800, immutable";
    return Results.File(entry.Data, entry.ContentType);
});

app.MapGet("/api/lunar", (HttpContext ctx) =>
{
    var l = HaoNav.Lunar.Now();
    ctx.Response.Headers["Cache-Control"] = l != null ? "public, max-age=3600" : "no-store";
    return l == null ? Msg(-1, "农历不可用") : Msg(0, "ok", l);
});

app.MapGet("/api/weather", async (HttpContext ctx) =>
{
    var w = await weather.GetAsync(cache.GetSite().WeatherCity);
    // 关键：仅成功结果缓存 5 分钟；失败时必须 no-store，否则浏览器会缓存错误导致点击重试无效
    ctx.Response.Headers["Cache-Control"] = w != null ? "public, max-age=300" : "no-store";
    return w == null ? Msg(-1, "天气服务暂不可用") : Msg(0, "ok", w);
});

// ============ 5. 认证与防爆破 ============
app.MapPost("/api/login", async (HttpContext ctx) =>
{
    var ip = sec.GetClientIp(ctx);
    if (!sec.AllowRate("login", ip, 12, 60))
    {
        ctx.Response.StatusCode = 429;
        return Msg(429, "登录尝试过于频繁，请 1 分钟后再试");
    }
    var lockSec = sec.CheckLoginLockout(ip);
    if (lockSec > 0)
    {
        ctx.Response.StatusCode = 429;
        return Msg(429, $"错误次数过多，IP 已临时锁定，请 {Math.Ceiling(lockSec / 60.0)} 分钟后再试");
    }

    HaoNav.LoginRequest body;
    try { body = await JsonSerializer.DeserializeAsync(ctx.Request.Body, HaoNav.HaoNavJsonContext.Default.LoginRequest) ?? new(); }
    catch { return Msg(-1, "请求格式错误"); }

    var user = (body.UserName ?? "").Trim();
    if (!db.VerifyPassword(user, body.Password ?? ""))
    {
        var (remain, locked) = sec.RecordLoginFailure(ip);
        if (locked > 0)
        {
            ctx.Response.StatusCode = 429;
            return Msg(429, "连续失败 5 次，IP 已锁定 15 分钟");
        }
        return Msg(-1, $"用户名或密码错误（剩余 {remain} 次尝试机会）");
    }

    sec.RecordLoginSuccess(ip);
    IssueAuthCookie(ctx, user);
    return Msg(0, "ok", new Dictionary<string, string> { ["token"] = cache.AuthToken, ["username"] = user });
});

// 登出仅用 POST（防跨站 <img src="/api/logout"> CSRF 强制登出）
app.MapPost("/api/logout", (HttpContext ctx) =>
{
    ctx.Response.Cookies.Delete(HaoNav.Auth.CookieName, new CookieOptions { Path = "/" });
    return Msg(0, "ok");
});

// 兼容旧改密表单接口（动态读取当前管理员用户名，要求 >=8 位并轮换会话密钥）
app.MapPost("/api/password", async (HttpContext ctx) =>
{
    if (!IsAdmin(ctx.Request)) return Msg(401, "未授权");
    var form = await ctx.Request.ReadFormAsync();
    var curUser = cache.AdminUsername;
    if (!db.VerifyPassword(curUser, form["old"].ToString())) return Msg(-1, "当前密码不正确");
    var nw = form["new"].ToString();
    if (nw.Length < 8) return Msg(-1, "外网部署安全要求：新密码至少 8 位");
    db.ChangePassword(curUser, nw);
    db.SetOption("auth_secret", HaoNav.Auth.RandomToken());
    cache.InvalidateAuth();
    IssueAuthCookie(ctx, curUser);
    return Msg(0, "密码已修改，其他设备会话已自动失效");
});

// ============ 6. 管理接口（Cookie 或 X-HaoNav-Token）============
app.MapGet("/api/admin/token", (HttpRequest req) =>
    IsAdmin(req)
        ? Msg(0, "ok", new Dictionary<string, string> { ["token"] = cache.AuthToken, ["username"] = cache.AdminUsername })
        : Msg(401, "未授权"));

// 安全态势体检
app.MapGet("/api/admin/security", (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var u = cache.AdminUsername;
    return Msg(0, "ok", new HaoNav.SecurityStatus
    {
        Username = u,
        IsDefaultUsername = u.Equals("admin", StringComparison.OrdinalIgnoreCase),
        IsDefaultPassword = db.IsDefaultPassword(),
        LastLoginIp = sec.LastLoginIp,
        LastLoginTime = sec.LastLoginTime,
        BlockedLogins = sec.BlockedLoginCount,
        RateLimited = sec.RateLimitedCount,
    });
});

// 自定义修改管理员用户名和/或密码（同时轮换 auth_secret 作废全部旧会话）
app.MapPost("/api/admin/credentials", async (HttpContext ctx) =>
{
    if (!IsAdmin(ctx.Request)) return Msg(401, "未授权");
    HaoNav.CredentialsRequest body;
    try { body = await JsonSerializer.DeserializeAsync(ctx.Request.Body, HaoNav.HaoNavJsonContext.Default.CredentialsRequest) ?? new(); }
    catch { return Msg(-1, "请求格式错误"); }

    var curUser = cache.AdminUsername;
    if (!db.VerifyPassword(curUser, body.OldPassword ?? ""))
        return Msg(-1, "当前密码验证失败");

    var newUser = string.IsNullOrWhiteSpace(body.NewUsername) ? curUser : body.NewUsername.Trim();
    if (!HaoNav.SecurityGuard.IsValidUsername(newUser))
        return Msg(-1, "用户名需为 3~32 位字母、数字、下划线、点或中划线");

    var newPwd = body.NewPassword ?? "";
    if (!string.IsNullOrEmpty(newPwd) && newPwd.Length < 8)
        return Msg(-1, "为了外网安全，新密码至少需要 8 位");

    if (newUser.Equals(curUser, StringComparison.Ordinal) && string.IsNullOrEmpty(newPwd))
        return Msg(-1, "请修改用户名或输入新密码");

    var updatedUser = db.UpdateCredentials(curUser, newUser, string.IsNullOrEmpty(newPwd) ? null : newPwd);
    // 轮换会话签名密钥，令所有历史 Cookie 立即作废，并为当前浏览器签发新 Cookie
    db.SetOption("auth_secret", HaoNav.Auth.RandomToken());
    cache.InvalidateAuth();
    IssueAuthCookie(ctx, updatedUser);
    return Msg(0, "凭据已更新，其他设备会话已自动失效", new Dictionary<string, string> { ["username"] = updatedUser });
});

// 一键轮换 API Token（防泄露）
app.MapPost("/api/admin/token/rotate", (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var newTok = HaoNav.Auth.RandomToken();
    db.SetOption("auth_token", newTok);
    cache.InvalidateAuth();
    return Msg(0, "API Token 已重置，旧 Token 已立即失效", new Dictionary<string, string> { ["token"] = newTok });
});

// 一键注销所有其他设备会话
app.MapPost("/api/admin/sessions/revoke", (HttpContext ctx) =>
{
    if (!IsAdmin(ctx.Request)) return Msg(401, "未授权");
    db.SetOption("auth_secret", HaoNav.Auth.RandomToken());
    cache.InvalidateAuth();
    IssueAuthCookie(ctx, cache.AdminUsername);
    return Msg(0, "已强制注销其他所有登录会话");
});

// 空间管理
app.MapGet("/api/admin/spaces", (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    cache.FlushClicks(); // 让后台统计看到最新点击数
    return Msg(0, "ok", db.SpacesAll());
});

app.MapPost("/api/admin/spaces", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var s = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Space) ?? new();
    if (!ValidSpace(s, out var err)) return Msg(-1, err);
    try { var id = db.AddSpace(s); cache.InvalidateData(); return Msg(0, "ok", id); }
    catch { return Msg(-1, "URL 标识已存在，请换一个"); }
});

app.MapPut("/api/admin/spaces/{id:int}", async (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var s = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Space) ?? new();
    if (!ValidSpace(s, out var err)) return Msg(-1, err);
    s.Id = id;
    try { db.UpdateSpace(s); cache.InvalidateData(); return Msg(0, "ok"); }
    catch { return Msg(-1, "URL 标识已存在，请换一个"); }
});

app.MapDelete("/api/admin/spaces/{id:int}", (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    if (!db.DeleteSpace(id)) return Msg(-1, "至少需要保留一个导航空间");
    cache.InvalidateData();
    return Msg(0, "ok");
});

// 分类 & 链接管理
app.MapGet("/api/admin/categories", (HttpRequest req, int spaceId = 0) =>
    IsAdmin(req) ? Msg(0, "ok", db.CategoriesAll(spaceId)) : Msg(401, "未授权"));

app.MapGet("/api/admin/links", (HttpRequest req, int spaceId = 0, int fid = 0, string? kw = null) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    cache.FlushClicks();
    return Msg(0, "ok", db.LinksAll(spaceId, fid, kw ?? ""));
});

app.MapPost("/api/admin/categories", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var c = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Category) ?? new();
    if (string.IsNullOrWhiteSpace(c.Name)) return Msg(-1, "分类名不能为空");
    try { var id = db.AddCategory(c); cache.InvalidateData(); return Msg(0, "ok", id); }
    catch { return Msg(-1, "该空间下已存在同名分类"); }
});

app.MapPut("/api/admin/categories/{id:int}", async (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var c = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Category) ?? new();
    c.Id = id;
    try { db.UpdateCategory(c); cache.InvalidateData(); return Msg(0, "ok"); }
    catch { return Msg(-1, "该空间下已存在同名分类"); }
});

app.MapDelete("/api/admin/categories/{id:int}", (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    db.DeleteCategory(id);
    cache.InvalidateData();
    return Msg(0, "ok");
});

app.MapPost("/api/admin/links", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var l = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Link) ?? new();
    if (!ValidLink(l, out var err)) return Msg(-1, err);
    var id = db.AddLink(l);
    cache.InvalidateData();
    return Msg(0, "ok", id);
});

app.MapPut("/api/admin/links/{id:int}", async (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var l = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.Link) ?? new();
    if (!ValidLink(l, out var err)) return Msg(-1, err);
    l.Id = id;
    try { db.UpdateLink(l); cache.InvalidateData(); return Msg(0, "ok"); }
    catch { return Msg(-1, "该空间下已存在相同主地址的书签"); }
});

app.MapPost("/api/admin/links/move", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var body = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.MoveLinksRequest) ?? new();
    if (body.Ids.Count == 0 || body.SpaceId <= 0 || body.Fid <= 0) return Msg(-1, "请选择目标空间、分类和链接");
    var (moved, skipped) = db.MoveLinks(body.Ids, body.SpaceId, body.Fid);
    cache.InvalidateData();
    return Msg(0, skipped > 0 ? $"已移动 {moved} 条，{skipped} 条因目标空间已有相同 URL 跳过" : $"已成功移动 {moved} 条链接");
});

app.MapDelete("/api/admin/links/{id:int}", (HttpRequest req, int id) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    db.DeleteLink(id);
    cache.InvalidateData();
    return Msg(0, "ok");
});

app.MapPut("/api/admin/settings", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var s = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.SiteInfo) ?? new();
    if (!HaoNav.SecurityGuard.IsSafeAssetUrl(s.Logo) || !HaoNav.SecurityGuard.IsSafeAssetUrl(s.Banner))
        return Msg(-1, "Logo 或横幅 URL 仅允许 http/https 或站内路径");
    db.SetSite(s);
    cache.InvalidateData();
    return Msg(0, "ok");
});

// 导出：Netscape 书签 HTML
app.MapGet("/api/admin/export", (HttpRequest req, int spaceId = 0) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var sid = spaceId > 0 ? spaceId : db.DefaultSpaceId();
    var sp = db.GetSpaceById(sid);
    var sb = new System.Text.StringBuilder();
    sb.AppendLine("<!DOCTYPE NETSCAPE-Bookmark-file-1><META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\"><TITLE>Bookmarks</TITLE><H1>Bookmarks</H1><DL><p>");
    foreach (var c in db.Categories(true, sid))
    {
        sb.AppendLine($"    <DT><H3>{System.Net.WebUtility.HtmlEncode(c.Name)}</H3>");
        sb.AppendLine("    <DL><p>");
        foreach (var l in db.Links(true, sid, c.Id))
        {
            sb.AppendLine($"        <DT><A HREF=\"{System.Net.WebUtility.HtmlEncode(l.Url)}\">{System.Net.WebUtility.HtmlEncode(l.Title)}</A>");
            for (var i = 1; i < l.Urls.Count; i++)
                sb.AppendLine($"        <DT><A HREF=\"{System.Net.WebUtility.HtmlEncode(l.Urls[i].Url)}\">{System.Net.WebUtility.HtmlEncode(l.Title)}(备用{i})</A>");
        }
        sb.AppendLine("    </DL><p>");
    }
    sb.AppendLine("</DL><p>");
    var fname = $"haonav-{sp?.Slug ?? "bookmarks"}.html";
    return Results.File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/html", fname);
});

// 导入：Netscape 书签 HTML（严格校验 http/https 防 XSS）
app.MapPost("/api/admin/import", async (HttpRequest req, int spaceId = 0) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var sid = spaceId > 0 ? spaceId : db.DefaultSpaceId();
    using var reader = new StreamReader(req.Body);
    var html = await reader.ReadToEndAsync();
    var (cats, links) = BookmarkParser.Parse(html);
    var catMap = new Dictionary<string, int>();
    foreach (var c in db.CategoriesAll(sid)) catMap[c.Name] = c.Id;
    foreach (var name in cats.Where(n => !catMap.ContainsKey(n)))
        catMap[name] = db.AddCategory(new HaoNav.Category { SpaceId = sid, Name = name });
    var ok = 0; var fail = 0;
    foreach (var (cat, title, url) in links)
    {
        if (!HaoNav.SecurityGuard.IsSafeHttpUrl(url, out _)) { fail++; continue; }
        var fid = cat != null && catMap.TryGetValue(cat, out var cid) ? cid : catMap.GetValueOrDefault("未分类", 0);
        if (fid == 0) fid = catMap["未分类"] = db.AddCategory(new HaoNav.Category { SpaceId = sid, Name = "未分类" });
        db.AddLink(new HaoNav.Link { SpaceId = sid, Fid = fid, Title = title, Url = url });
        ok++;
    }
    cache.InvalidateData();
    return Msg(0, $"导入完成：{ok} 条成功，{fail} 条跳过");
});

// 安全抓取公开网址标题与描述（供前台/后台快捷添加书签自动填充；带 SSRF 防护）
app.MapGet("/api/admin/fetch-meta", async (HttpRequest req, string? url = null) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    if (string.IsNullOrWhiteSpace(url)) return Msg(-1, "请输入网址");
    var meta = await checker.FetchMetaAsync(url);
    return meta == null ? Msg(-1, "该地址无法从公网读取标题（内网或受限站点请直接输入名称）") : Msg(0, "ok", meta);
});

// ---------- 书签失效检测 ----------
app.MapPost("/api/admin/check/start", async (HttpRequest req) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var body = await JsonSerializer.DeserializeAsync(req.Body, HaoNav.HaoNavJsonContext.Default.CheckStartRequest) ?? new();
    var job = checker.Start(body.Ids, body.SpaceId, body.Fid, body.DeadOnly);
    return Msg(0, "ok", job);
});

app.MapGet("/api/admin/check/status/{jobId}", (HttpRequest req, string jobId) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    var job = checker.Get(jobId);
    return job == null ? Msg(-1, "任务不存在") : Msg(0, "ok", job);
});

app.MapGet("/api/admin/check/stats", (HttpRequest req, int spaceId = 0) =>
{
    if (!IsAdmin(req)) return Msg(401, "未授权");
    return Msg(0, "ok", db.CheckStats(spaceId));
});

// ============ 7. 静态文件强缓存策略 ============
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var p = ctx.Context.Request.Path.Value ?? "";
        if (p.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase) ||
            p.StartsWith("/static/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=31536000, immutable";
        }
        else if (p.EndsWith(".html", StringComparison.OrdinalIgnoreCase) || p == "/")
        {
            ctx.Context.Response.Headers["Cache-Control"] = "no-cache";
        }
    },
});
app.MapFallbackToFile("index.html");
app.Run();

/// <summary>解析 Netscape 书签格式：仅接受 http/https 协议，杜绝 javascript: 注入</summary>
public static class BookmarkParser
{
    private static readonly Regex TokenRegex = new(@"<(H3|A)\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex AttrRegex = new(@"HREF=""([^""]+)""", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex InnerRegex = new(@">([^<]*)</(H3|A)>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static (List<string>, List<(string?, string, string)>) Parse(string html)
    {
        var cats = new List<string>();
        var links = new List<(string?, string, string)>();
        string? current = null;
        var matches = TokenRegex.Matches(html);
        for (var i = 0; i < matches.Count; i++)
        {
            var tag = matches[i].Value;
            var isH3 = tag.StartsWith("<H3", StringComparison.OrdinalIgnoreCase);
            var rest = html[(matches[i].Index + matches[i].Length)..];
            var inner = InnerRegex.Match(">" + (i + 1 < matches.Count ? html[(matches[i].Index + matches[i].Length)..matches[i + 1].Index] : rest));
            var text = inner.Success ? System.Net.WebUtility.HtmlDecode(inner.Groups[1].Value).Trim() : "";
            if (isH3)
            {
                current = string.IsNullOrEmpty(text) ? null : text;
                if (current != null && !cats.Contains(current)) cats.Add(current);
            }
            else
            {
                var href = AttrRegex.Match(tag);
                if (href.Success)
                {
                    var decoded = System.Net.WebUtility.HtmlDecode(href.Groups[1].Value).Trim();
                    if (HaoNav.SecurityGuard.IsSafeHttpUrl(decoded, out _))
                        links.Add((current, string.IsNullOrEmpty(text) ? decoded : text, decoded));
                }
            }
        }
        return (cats, links);
    }
}
