using System.Security.Cryptography;

namespace HaoNav;

/// <summary>认证辅助：PBKDF2 口令散列 + HMAC Cookie 令牌（无状态，重启即失效可选持久）</summary>
public static class Auth
{
    private const int Iterations = 100_000;
    public const string CookieName = "hn_auth";
    public const string TokenHeader = "X-HaoNav-Token";

    public static string RandomSalt() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static string RandomToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public static string Pbkdf2(string password, string salt)
    {
        var bytes = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromHexString(salt), Iterations, HashAlgorithmName.SHA256, 32);
        return Convert.ToHexString(bytes);
    }

    /// <summary>cookie = expiry|hmac(secret, user|expiry)</summary>
    public static string MakeCookieValue(string secret, string user, int days = 7)
    {
        var expiry = DateTimeOffset.UtcNow.AddDays(days).ToUnixTimeSeconds().ToString();
        return $"{expiry}|{Hmac(secret, $"{user}|{expiry}")}";
    }

    public static bool FixedEquals(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b)) return false;
        var ba = System.Text.Encoding.UTF8.GetBytes(a);
        var bb = System.Text.Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }

    public static bool ValidCookie(string secret, string user, string? cookie)
    {
        if (string.IsNullOrEmpty(cookie)) return false;
        var parts = cookie.Split('|');
        if (parts.Length != 2 || !long.TryParse(parts[0], out var exp)) return false;
        if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() > exp) return false;
        return FixedEquals(parts[1], Hmac(secret, $"{user}|{parts[0]}"));
    }

    private static string Hmac(string secret, string data)
    {
        using var h = new HMACSHA256(System.Text.Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(h.ComputeHash(System.Text.Encoding.UTF8.GetBytes(data)));
    }
}
