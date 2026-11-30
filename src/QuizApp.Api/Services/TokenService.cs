using System.Security.Cryptography;
using System.Text;

namespace QuizApp.Api.Services;

/// <summary>
/// Token sesi ringan bertanda tangan HMAC-SHA256: "role.id.expUnix.signature" (base64url).
/// Mudah dikirim lewat header Authorization oleh XMLHttpRequest di Safari iOS 5.
/// </summary>
public sealed class TokenService
{
    private readonly byte[] _key;
    private readonly TimeSpan _studentLifetime = TimeSpan.FromDays(30);
    private readonly TimeSpan _adminLifetime = TimeSpan.FromHours(12);

    public TokenService(byte[] key) => _key = key;

    public string Issue(string role, long id, DateTimeOffset? now = null)
    {
        var t = now ?? DateTimeOffset.UtcNow;
        var exp = t.Add(role == "admin" ? _adminLifetime : _studentLifetime).ToUnixTimeSeconds();
        var payload = $"{role}.{id}.{exp}";
        return payload + "." + Sign(payload);
    }

    public (string Role, long Id)? Validate(string? token, DateTimeOffset? now = null)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var parts = token.Split('.');
        if (parts.Length != 4) return null;
        var payload = $"{parts[0]}.{parts[1]}.{parts[2]}";
        var expectedSig = Encoding.ASCII.GetBytes(Sign(payload));
        var actualSig = Encoding.ASCII.GetBytes(parts[3]);
        if (!CryptographicOperations.FixedTimeEquals(expectedSig, actualSig)) return null;
        if (!long.TryParse(parts[1], out var id) || !long.TryParse(parts[2], out var exp)) return null;
        if ((now ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() > exp) return null;
        return (parts[0], id);
    }

    private string Sign(string payload)
    {
        using var h = new HMACSHA256(_key);
        var sig = h.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(sig).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    /// <summary>Memuat kunci rahasia dari file (dibuat otomatis bila belum ada).</summary>
    public static byte[] LoadOrCreateKey(string path)
    {
        if (File.Exists(path))
        {
            var existing = File.ReadAllText(path).Trim();
            if (existing.Length > 0) return Convert.FromBase64String(existing);
        }
        var key = RandomNumberGenerator.GetBytes(32);
        File.WriteAllText(path, Convert.ToBase64String(key));
        return key;
    }
}
