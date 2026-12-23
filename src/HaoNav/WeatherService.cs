using System.Collections.Concurrent;
using System.Text.Json;

namespace HaoNav;

/// <summary>
/// 天气服务：Open-Meteo 免费源（无 key）。
/// 地理编码 24h 缓存，实况 30 分钟缓存；使用单飞锁防止缓存过期瞬间并发击穿上游。
/// </summary>
public sealed class WeatherService
{
    private readonly HttpClient _http = new(new SocketsHttpHandler
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        ConnectTimeout = TimeSpan.FromSeconds(5),
    })
    {
        Timeout = TimeSpan.FromSeconds(8),
    };

    private readonly ConcurrentDictionary<string, ((double Lat, double Lon) geo, DateTimeOffset at)> _geoCache = new();
    private readonly ConcurrentDictionary<string, (WeatherInfo wx, DateTimeOffset at)> _wxCache = new();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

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

            var (lat, lon) = await GeocodeAsync(city);
            if (lat == 0 && lon == 0) return null;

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
            return info;
        }
        catch
        {
            // 上游抖动时若有过期缓存则优雅降级返回旧值，否则返回 null
            return _wxCache.TryGetValue(city, out var stale) ? stale.wx : null;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<(double, double)> GeocodeAsync(string city)
    {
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
