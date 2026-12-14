using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CustomerService.IntegrationTests.Api;

/// <summary>
/// Plays the Identity service's token-signing role: mints RS256 access tokens shaped like Identity's,
/// signed with a test RSA key that <see cref="FakeIdentityService"/> publishes in its JWKS.
/// </summary>
internal static class TestTokens
{
    public const string Issuer = "insurance-identity-service";
    public const string Audience = "insurance-platform";

    public static readonly string[] AllCustomerPermissions =
        ["customer:read", "customer:create", "customer:update", "customer:deactivate"];

    /// <summary>The key the fake Identity publishes, as the real Identity service does.</summary>
    public static readonly RsaSecurityKey SigningKey = CreateKey();

    public static string For(Guid tenantId, params string[] permissions) =>
        Sign(Claims(tenantId, permissions), new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256));

    /// <summary>A well-formed token signed with a key Identity never published.</summary>
    /// <summary>A valid token for a known user id (the <c>sub</c> claim).</summary>
    public static string ForSubject(string subject, Guid tenantId, params string[] permissions) =>
        Sign(Claims(tenantId, permissions, subject), new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256));

    public static string SignedWithUnknownKey(Guid tenantId, params string[] permissions) =>
        Sign(Claims(tenantId, permissions), new SigningCredentials(CreateKey(), SecurityAlgorithms.RsaSha256));

    /// <summary>A token signed with a shared HMAC secret. Must not be accepted.</summary>
    public static string SignedWithSharedSecret(Guid tenantId, params string[] permissions) =>
        Sign(
            Claims(tenantId, permissions),
            new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("dev-only-signing-key-change-me-0123456789abcdef")),
                SecurityAlgorithms.HmacSha256));

    /// <summary>Correctly signed, but for another audience or from another issuer.</summary>
    public static string WithIssuerAndAudience(Guid tenantId, string issuer, string audience) =>
        Sign(Claims(tenantId, AllCustomerPermissions), new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256), issuer, audience);

    /// <summary>Correctly signed, but expired a minute ago (beyond the 30-second clock skew).</summary>
    public static string Expired(Guid tenantId) =>
        Sign(Claims(tenantId, AllCustomerPermissions), new SigningCredentials(SigningKey, SecurityAlgorithms.RsaSha256), expires: DateTime.UtcNow.AddMinutes(-1));

    private static List<Claim> Claims(Guid tenantId, string[] permissions, string? subject = null)
    {
        var claims = new List<Claim>
        {
            new("sub", subject ?? Guid.NewGuid().ToString()),
            new("tenant_id", tenantId.ToString()),
            new("role", "TENANT_ADMIN"),
        };
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));
        return claims;
    }

    private static string Sign(
        List<Claim> claims,
        SigningCredentials credentials,
        string issuer = Issuer,
        string audience = Audience,
        DateTime? expires = null)
    {
        var expiresAt = expires ?? DateTime.UtcNow.AddMinutes(15);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = expiresAt.AddMinutes(-15),
            NotBefore = expiresAt.AddMinutes(-15),
            Expires = expiresAt,
            SigningCredentials = credentials,
        });
    }

    private static RsaSecurityKey CreateKey()
    {
        var key = new RsaSecurityKey(RSA.Create(2048));
        key.KeyId = Base64UrlEncoder.Encode(key.ComputeJwkThumbprint());
        return key;
    }
}
