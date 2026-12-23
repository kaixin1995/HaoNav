using System.Text.Json.Serialization;

namespace HaoNav;

/// <summary>导航空间（单人多导航本，各自拥有独立 URL、分类树、链接与可选独立主题）</summary>
public sealed class Space
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("subtitle")] public string Subtitle { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("icon")] public string Icon { get; set; } = "";
    /// <summary>留空=跟随站点默认主题；非空=此空间单独覆盖主题</summary>
    [JsonPropertyName("theme")] public string Theme { get; set; } = "";
    [JsonPropertyName("banner")] public string Banner { get; set; } = "";
    /// <summary>0=公开 1=私有（登录后可见）2=隐藏（仅后台可见）</summary>
    [JsonPropertyName("property")] public int Property { get; set; }
    [JsonPropertyName("weight")] public int Weight { get; set; }
    [JsonPropertyName("is_default")] public int IsDefault { get; set; }
    [JsonPropertyName("cat_count")] public int CatCount { get; set; }
    [JsonPropertyName("link_count")] public int LinkCount { get; set; }
    [JsonPropertyName("click_count")] public long ClickCount { get; set; }
}

/// <summary>分类——字段与原站 on_categorys 表一一对应，扩展 space_id 支持多空间</summary>
public sealed class Category
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("space_id")] public int SpaceId { get; set; } = 1;
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("add_time")] public string AddTime { get; set; } = "";
    [JsonPropertyName("up_time")] public string UpTime { get; set; } = "";
    [JsonPropertyName("weight")] public int Weight { get; set; }
    /// <summary>0=公开 1=私有（登录后可见）2=隐藏（仅后台可见，前台永不显示）</summary>
    [JsonPropertyName("property")] public int Property { get; set; }
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("icon")] public string Icon { get; set; } = "";
    [JsonPropertyName("font_icon")] public string FontIcon { get; set; } = "";
    [JsonPropertyName("fid")] public int Fid { get; set; }
}

/// <summary>链接——字段与原站 on_links 表一一对应；space_id、多地址与检测状态为本系统扩展</summary>
public sealed class Link
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("space_id")] public int SpaceId { get; set; } = 1;
    [JsonPropertyName("fid")] public int Fid { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("add_time")] public string AddTime { get; set; } = "";
    [JsonPropertyName("up_time")] public string UpTime { get; set; } = "";
    [JsonPropertyName("weight")] public int Weight { get; set; }
    /// <summary>0=公开 1=私有（登录后可见）2=隐藏（仅后台可见）</summary>
    [JsonPropertyName("property")] public int Property { get; set; }
    [JsonPropertyName("click")] public long Click { get; set; }
    [JsonPropertyName("topping")] public int Topping { get; set; }
    [JsonPropertyName("iconurl")] public string IconUrl { get; set; } = "";
    /// <summary>全部地址（含主地址，最多 20 个；urls[0].url 同步到 on_links.url 保持原站兼容）</summary>
    [JsonPropertyName("urls")] public List<LinkUrl> Urls { get; set; } = new();
    /// <summary>检测状态：0=未测 1=正常 2=失效 3=超时</summary>
    [JsonPropertyName("check_status")] public int CheckStatus { get; set; }
    [JsonPropertyName("check_code")] public int CheckCode { get; set; }
    [JsonPropertyName("check_ms")] public int CheckMs { get; set; }
    [JsonPropertyName("check_time")] public string CheckTime { get; set; } = "";
}

/// <summary>书签地址（多地址支持，上限 20/书签）</summary>
public sealed class LinkUrl
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    /// <summary>地址标签，如 "主线路/备用1/镜像"</summary>
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("weight")] public int Weight { get; set; }
    [JsonPropertyName("primary")] public bool Primary { get; set; }
}

/// <summary>批量检测任务</summary>
public sealed class CheckStartRequest
{
    [JsonPropertyName("ids")] public List<int>? Ids { get; set; }
    [JsonPropertyName("space_id")] public int SpaceId { get; set; }
    [JsonPropertyName("fid")] public int Fid { get; set; }
    /// <summary>仅检测已知失效/超时的</summary>
    [JsonPropertyName("deadOnly")] public bool DeadOnly { get; set; }
}

/// <summary>批量跨空间/跨分类移动链接</summary>
public sealed class MoveLinksRequest
{
    [JsonPropertyName("ids")] public List<int> Ids { get; set; } = new();
    [JsonPropertyName("space_id")] public int SpaceId { get; set; }
    [JsonPropertyName("fid")] public int Fid { get; set; }
}

/// <summary>跨空间全局搜索命中项</summary>
public sealed class GlobalSearchHit
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("iconurl")] public string IconUrl { get; set; } = "";
    [JsonPropertyName("space_id")] public int SpaceId { get; set; }
    [JsonPropertyName("space_slug")] public string SpaceSlug { get; set; } = "";
    [JsonPropertyName("space_name")] public string SpaceName { get; set; } = "";
    [JsonPropertyName("cat_name")] public string CatName { get; set; } = "";
}

/// <summary>站点设置（on_options 里的 KV 平铺成对象）</summary>
public sealed class SiteInfo
{
    [JsonPropertyName("title")] public string Title { get; set; } = "开心导航";
    [JsonPropertyName("subtitle")] public string SubTitle { get; set; } = "个人导航站";
    [JsonPropertyName("logo")] public string Logo { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("keyword")] public string Keyword { get; set; } = "导航,书签,搜索";
    [JsonPropertyName("footer")] public string Footer { get; set; } = "";
    [JsonPropertyName("icon_api")] public string IconApi { get; set; } = "https://favicon.im/{host}?larger=true";
    /// <summary>前台主题：baisu / dark / sou / mint / aurora / sunset / cyber / sakura</summary>
    [JsonPropertyName("theme")] public string Theme { get; set; } = "baisu";
    /// <summary>横幅背景图 URL（空=内置渐变）</summary>
    [JsonPropertyName("banner")] public string Banner { get; set; } = "";
    /// <summary>天气城市名（走 Open-Meteo 免费源）</summary>
    [JsonPropertyName("weather_city")] public string WeatherCity { get; set; } = "上海";
    /// <summary>0=游客可浏览 1=全站私有</summary>
    [JsonPropertyName("private")] public int Private { get; set; }
}

public sealed class LoginRequest
{
    [JsonPropertyName("username")] public string UserName { get; set; } = "";
    [JsonPropertyName("password")] public string Password { get; set; } = "";
}

/// <summary>自定义修改管理员用户名和/或密码</summary>
public sealed class CredentialsRequest
{
    [JsonPropertyName("old_password")] public string OldPassword { get; set; } = "";
    [JsonPropertyName("new_username")] public string NewUsername { get; set; } = "";
    [JsonPropertyName("new_password")] public string NewPassword { get; set; } = "";
}

/// <summary>后台安全态势概览</summary>
public sealed class SecurityStatus
{
    [JsonPropertyName("username")] public string Username { get; set; } = "";
    [JsonPropertyName("is_default_username")] public bool IsDefaultUsername { get; set; }
    [JsonPropertyName("is_default_password")] public bool IsDefaultPassword { get; set; }
    [JsonPropertyName("last_login_ip")] public string LastLoginIp { get; set; } = "";
    [JsonPropertyName("last_login_time")] public string LastLoginTime { get; set; } = "";
    [JsonPropertyName("blocked_logins")] public long BlockedLogins { get; set; }
    [JsonPropertyName("rate_limited")] public long RateLimited { get; set; }
}

/// <summary>线程安全的检测任务快照（避免并发序列化竞争）</summary>
public sealed class CheckJobSnapshot
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("state")] public string State { get; set; } = "running";
    [JsonPropertyName("total")] public int Total { get; set; }
    [JsonPropertyName("done")] public int Done { get; set; }
    [JsonPropertyName("results")] public List<CheckResultRow> Results { get; set; } = new();
    [JsonPropertyName("startedAt")] public DateTimeOffset StartedAt { get; set; }
}

/// <summary>天气实况（Open-Meteo）</summary>
public sealed class WeatherInfo
{
    [JsonPropertyName("city")] public string City { get; set; } = "";
    [JsonPropertyName("temp")] public string Temp { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
    [JsonPropertyName("icon")] public string Icon { get; set; } = "";
    [JsonPropertyName("humidity")] public string Humidity { get; set; } = "";
    [JsonPropertyName("wind")] public string Wind { get; set; } = "";
    [JsonPropertyName("updated")] public string Updated { get; set; } = "";
}

/// <summary>农历信息</summary>
public sealed class LunarInfo
{
    [JsonPropertyName("ganzhi")] public string Ganzhi { get; set; } = "";
    [JsonPropertyName("month")] public string Month { get; set; } = "";
    [JsonPropertyName("day")] public string Day { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
}

/// <summary>安全抓取网页元信息（快捷添加书签自动填标题/描述）</summary>
public sealed class PageMeta
{
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
}

public sealed class ApiMessage
{
    [JsonPropertyName("code")] public int Code { get; set; }
    [JsonPropertyName("msg")] public string Msg { get; set; } = "";
    [JsonPropertyName("data")] public object? Data { get; set; }
}
