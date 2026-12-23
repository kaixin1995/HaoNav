using System.Text.Json.Serialization;

namespace HaoNav;

/// <summary>NativeAOT 兼容：全量源生成 JSON 上下文（零反射序列化）</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Space))]
[JsonSerializable(typeof(List<Space>))]
[JsonSerializable(typeof(Category))]
[JsonSerializable(typeof(List<Category>))]
[JsonSerializable(typeof(Link))]
[JsonSerializable(typeof(List<Link>))]
[JsonSerializable(typeof(LinkUrl))]
[JsonSerializable(typeof(List<LinkUrl>))]
[JsonSerializable(typeof(CheckStartRequest))]
[JsonSerializable(typeof(MoveLinksRequest))]
[JsonSerializable(typeof(GlobalSearchHit))]
[JsonSerializable(typeof(List<GlobalSearchHit>))]
[JsonSerializable(typeof(LinkChecker.Job))]
[JsonSerializable(typeof(CheckJobSnapshot))]
[JsonSerializable(typeof(CheckResultRow))]
[JsonSerializable(typeof(List<CheckResultRow>))]
[JsonSerializable(typeof(SiteInfo))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(CredentialsRequest))]
[JsonSerializable(typeof(SecurityStatus))]
[JsonSerializable(typeof(ApiMessage))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, long>))]
[JsonSerializable(typeof(WeatherInfo))]
[JsonSerializable(typeof(LunarInfo))]
[JsonSerializable(typeof(PageMeta))]
public sealed partial class HaoNavJsonContext : JsonSerializerContext;
