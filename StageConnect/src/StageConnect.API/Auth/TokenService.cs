using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using StageConnect.API.Models;

namespace StageConnect.API.Auth;

public sealed class TokenService
{
    public const string SchemeName = "StageConnectToken";
    public const string CookieName = "sc_auth";
    private const string Issuer = "StageConnect.API";
    private const string Audience = "StageConnect.Clients";
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromDays(7);

    private readonly byte[] _key;

    public TokenService(IConfiguration config, IHostEnvironment env, ILogger<TokenService> logger)
    {
        var rawKey = config["Auth:SigningKey"];
        if (!string.IsNullOrWhiteSpace(rawKey) && Encoding.UTF8.GetByteCount(rawKey) >= 32)
        {
            _key = Encoding.UTF8.GetBytes(rawKey);
        }
        else if (env.IsDevelopment())
        {
            _key = RandomNumberGenerator.GetBytes(32);
            logger.LogWarning(
                "Auth:SigningKey absente ou trop courte (< 32 octets). Clé aléatoire éphémère générée en développement : " +
                "pense à configurer `dotnet user-secrets set \"Auth:SigningKey\" \"...\"` pour conserver les sessions au redémarrage.");
        }
        else
        {
            throw new InvalidOperationException(
                "La variable de configuration Auth:SigningKey (32 octets minimum) est obligatoire hors développement.");
        }
    }

    public string CreateToken(Utilisateur user, Candidat? candidat)
    {
        var now = DateTimeOffset.UtcNow;
        var headerJson = JsonSerializer.Serialize(new { alg = "HS256", typ = "JWT" });
        var payloadJson = JsonSerializer.Serialize(new
        {
            sub = user.Id.ToString(),
            email = user.Email.Trim().ToLowerInvariant(),
            name = user.NomComplet,
            role = user.Role,
            etudiantId = candidat?.Id ?? 0,
            iss = Issuer,
            aud = Audience,
            iat = now.ToUnixTimeSeconds(),
            exp = now.Add(TokenLifetime).ToUnixTimeSeconds()
        });

        var header = Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
        var payload = Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
        var unsignedToken = $"{header}.{payload}";
        var sig = Base64UrlEncode(ComputeSignature(unsignedToken));
        return $"{unsignedToken}.{sig}";
    }

    public ClaimsPrincipal? ValidateToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;

        var parts = token.Split('.');
        if (parts.Length != 3) return null;

        var unsignedToken = $"{parts[0]}.{parts[1]}";
        byte[] expectedSig = ComputeSignature(unsignedToken);
        byte[] actualSig;
        try
        {
            actualSig = Base64UrlDecode(parts[2]);
        }
        catch (FormatException)
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(expectedSig, actualSig))
            return null;

        try
        {
            var payloadBytes = Base64UrlDecode(parts[1]);
            using var doc = JsonDocument.Parse(payloadBytes);
            var root = doc.RootElement;

            if (!root.TryGetProperty("iss", out var issEl) || issEl.GetString() != Issuer) return null;
            if (!root.TryGetProperty("aud", out var audEl) || audEl.GetString() != Audience) return null;
            if (!root.TryGetProperty("exp", out var expEl) || !expEl.TryGetInt64(out var expUnix)) return null;
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expUnix) return null;

            var sub = root.GetProperty("sub").GetString() ?? "";
            var email = root.GetProperty("email").GetString() ?? "";
            var name = root.GetProperty("name").GetString() ?? "";
            var role = root.GetProperty("role").GetString() ?? "";
            var etudiantId = root.TryGetProperty("etudiantId", out var eidEl) ? eidEl.GetInt32() : 0;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(role)) return null;

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, sub),
                new(ClaimTypes.Email, email),
                new(ClaimTypes.Name, name),
                new(ClaimTypes.Role, role),
                new("etudiantId", etudiantId.ToString())
            };

            return new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        }
        catch
        {
            return null;
        }
    }

    public static void AppendAuthCookie(HttpResponse response, HttpRequest request, string token)
    {
        response.Cookies.Append(CookieName, token, new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = request.IsHttps,
            Path = "/",
            Expires = DateTimeOffset.UtcNow.Add(TokenLifetime)
        });
    }

    public static void ClearAuthCookie(HttpResponse response, HttpRequest request)
    {
        response.Cookies.Delete(CookieName, new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = request.IsHttps,
            Path = "/"
        });
    }

    private byte[] ComputeSignature(string data)
    {
        using var hmac = new HMACSHA256(_key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}