using System.Collections.Concurrent;
using System.Text.Json;

namespace HaoNav;

/// <summary>
/// 天气服务：Open-Meteo 免费源（无 key）。
/// - 内置中国主要城市经纬度，零地理编码耗时；其他城市地理编码 24h 缓存
/// - 实况 30 分钟内存缓存 + 磁盘持久化兜底（App_Data/weather.json），重启或上游短时抖动绝不空白
/// - 单飞锁防并发击穿 + 失败自动重试一次
/// </summary>
public sealed class WeatherService
{
    private static readonly Dictionary<string, (double Lat, double Lon)> BuiltinCities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["上海"] = (31.23, 121.47), ["上海市"] = (31.23, 121.47), ["Shanghai"] = (31.23, 121.47),
        ["北京"] = (39.90, 116.41), ["北京市"] = (39.90, 116.41), ["Beijing"] = (39.90, 116.41),
        ["广州"] = (23.13, 113.26), ["深圳"] = (22.54, 114.06), ["杭州"] = (30.27, 120.15),
        ["南京"] = (32.06, 118.80), ["苏州"] = (31.30, 120.59), ["成都"] = (30.57, 104.07),
        ["重庆"] = (29.56, 106.55), ["武汉"] = (30.59, 114.31), ["西安"] = (34.34, 108.94),
        ["天津"] = (39.08, 117.20), ["长沙"] = (28.23, 112.94), ["郑州"] = (34.75, 113.62),
        ["青岛"] = (36.07, 120.38), ["厦门"] = (24.48, 118.09), ["福州"] = (26.07, 119.30),
        ["合肥"] = (31.82, 117.23), ["济南"] = (36.65, 117.12), ["宁波"] = (29.87, 121.54),
        ["无锡"] = (31.49, 120.31), ["大连"] = (38.91, 121.61), ["沈阳"] = (41.80, 123.43),
        ["哈尔滨"] = (45.80, 126.53), ["长春"] = (43.82, 125.32), ["昆明"] = (25.04, 102.71),
        ["贵阳"] = (26.65, 106.63), ["南宁"] = (22.82, 108.37), ["海口"] = (20.04, 110.20),
        ["三亚"] = (18.25, 109.51), ["石家庄"] = (38.04, 114.51), ["太原"] = (37.87, 112.55),
        ["南昌"] = (28.68, 115.86), ["兰州"] = (36.06, 103.83), ["乌鲁木齐"] = (43.83, 87.62),
        ["香港"] = (22.32, 114.17), ["澳门"] = (22.20, 113.54), ["台北"] = (25.03, 121.57),
    };

    private readonly HttpClient _http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        ConnectTimeout = TimeSpan.FromSeconds(8),
        UseProxy = false,
    })
    {
        Timeout = TimeSpan.FromSeconds(12),
    };

    private readonly string _diskPath = Path.Combine(AppContext.BaseDirectory, "App_Data", "weather-cache.json");
    private readonly ConcurrentDictionary<string, ((double Lat, double Lon) geo, DateTimeOffset at)> _geoCache = new();
    private readonly ConcurrentDictionary<string, (WeatherInfo wx, DateTimeOffset at)> _wxCache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    public WeatherService()
    {
        LoadDiskCache();
    }

    public async Task<WeatherInfo?> GetAsync(string city)
    {
        if (string.IsNullOrWhiteSpace(city)) city = "上海";
        city = city.Trim();
        var now = DateTimeOffset.UtcNow;
        if (_wxCache.TryGetValue(city, out var hit) && now - hit.at < TimeSpan.FromMinutes(30))
            return hit.wx;

        var gate = _locks.GetOrAdd(city, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            now = DateTimeOffset.UtcNow;
            if (_wxCache.TryGetValue(city, out hit) && now - hit.at < TimeSpan.FromMinutes(30))
                return hit.wx;

            for (var attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    var (lat, lon) = await GeocodeAsync(city);
                    if (lat == 0 && lon == 0) break;

                    var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat:0.##}&longitude={lon:0.##}" +
                              "&current=temperature_2m,relative_humidity_2m,weather_code,wind_speed_10m&timezone=auto";
                    var json = await _http.GetStringAsync(url);
                    using var doc = JsonDocument.Parse(json);
                    var cur = doc.RootElement.GetProperty("current");
                    int code = cur.GetProperty("weather_code").GetInt32();
                    double temp = cur.GetProperty("temperature_2m").GetDouble();
                    int hum = cur.GetProperty("relative_humidity_2m").GetInt32();
                    double windKmh = cur.GetProperty("wind_speed_10m").GetDouble();

                    var info = new WeatherInfo
                    {
                        City = city,
                        Temp = $"{temp:0}°C",
                        Text = WmoText(code),
                        Icon = WmoIcon(code),
                        Humidity = $"{hum}%",
                        Wind = $"{Beaufort(windKmh)}级",
                        Updated = DateTime.Now.ToString("HH:mm"),
                    };
                    _wxCache[city] = (info, now);
                    SaveDiskCache(info);
                    return info;
                }
                catch when (attempt == 0)
                {
                    await Task.Delay(300);
                }
            }
        }
        catch { }
        finally
        {
            gate.Release();
        }

        // 上游抖动时优雅降级返回最近一次成功缓存，绝不轻易显示“暂不可用”
        return _wxCache.TryGetValue(city, out var stale) ? stale.wx : null;
    }

    private async Task<(double, double)> GeocodeAsync(string city)
    {
        if (BuiltinCities.TryGetValue(city, out var built)) return built;
        var now = DateTimeOffset.UtcNow;
        if (_geoCache.TryGetValue(city, out var g) && now - g.at < TimeSpan.FromHours(24)) return g.geo;

        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(city)}&count=1&language=zh&format=json";
        var json = await _http.GetStringAsync(url);
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
            return (0, 0);
        var r = results[0];
        var geo = (r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble());
        _geoCache[city] = (geo, now);
        return geo;
    }

    private void LoadDiskCache()
    {
        try
        {
            if (!File.Exists(_diskPath)) return;
            var raw = File.ReadAllText(_diskPath);
            var info = JsonSerializer.Deserialize(raw, HaoNavJsonContext.Default.WeatherInfo);
            if (info != null && !string.IsNullOrWhiteSpace(info.City))
            {
                // 启动时加载为过期缓存（立即触发一次后台/首次刷新，但如果上游暂时超时则立即兜底展示）
                var mtime = File.GetLastWriteTimeUtc(_diskPath);
                var at = DateTime.UtcNow - mtime < TimeSpan.FromMinutes(25)
                    ? new DateTimeOffset(mtime, TimeSpan.Zero)
                    : DateTimeOffset.UtcNow.AddHours(-1);
                _wxCache[info.City] = (info, at);
            }
        }
        catch { }
    }

    private void SaveDiskCache(WeatherInfo info)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_diskPath)!);
            File.WriteAllText(_diskPath, JsonSerializer.Serialize(info, HaoNavJsonContext.Default.WeatherInfo));
        }
        catch { }
    }

    private static string WmoText(int c) => c switch
    {
        0 => "晴", 1 => "大部晴朗", 2 => "多云", 3 => "阴",
        45 or 48 => "雾",
        51 or 53 or 55 => "毛毛雨", 56 or 57 => "冻毛毛雨",
        61 => "小雨", 63 => "中雨", 65 => "大雨", 66 or 67 => "冻雨",
        71 => "小雪", 73 => "中雪", 75 => "大雪", 77 => "雪粒",
        80 => "小阵雨", 81 => "阵雨", 82 => "强阵雨",
        85 or 86 => "阵雪",
        95 => "雷暴", 96 or 99 => "雷暴冰雹",
        _ => "未知",
    };

    private static string WmoIcon(int c) => c switch
    {
        0 => "☀️", 1 => "🌤️", 2 => "⛅", 3 => "☁️",
        45 or 48 => "🌫️",
        >= 51 and <= 57 => "🌦️",
        >= 61 and <= 67 => "🌧️",
        >= 71 and <= 77 => "🌨️",
        >= 80 and <= 82 => "🌧️",
        85 or 86 => "🌨️",
        >= 95 => "⛈️",
        _ => "🌡️",
    };

    private static int Beaufort(double kmh)
    {
        var ms = kmh / 3.6;
        var b = Math.Pow(ms / 0.836, 2.0 / 3.0);
        return Math.Max(0, Math.Min(12, (int)Math.Round(b)));
    }
}
