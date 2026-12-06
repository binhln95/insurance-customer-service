using System.ComponentModel.DataAnnotations;

namespace CustomerService.Api.Auth;

/// <summary>
/// How to reach insurance-identity-service, which checks every access token for this service (OAuth 2.0 token
/// introspection, RFC 7662). Bound from the "IdentityService" section.
/// </summary>
public sealed class IdentityServiceOptions
{
    public const string SectionName = "IdentityService";

    /// <summary>Path of Identity's introspection endpoint, relative to <see cref="Authority"/>.</summary>
    public const string IntrospectionPath = "/connect/introspect";

    /// <summary>Base URL of the Identity service, e.g. <c>http://localhost:5007</c>.</summary>
    [Required]
    [Url]
    public string Authority { get; set; } = null!;

    /// <summary>This service's client id at Identity. Identity answers introspection only for registered clients.</summary>
    [Required]
    public string ClientId { get; set; } = null!;

    /// <summary>This service's client secret at Identity. Must come from a secret store outside development.</summary>
    [Required]
    public string ClientSecret { get; set; } = null!;

    /// <summary>Refuse a plain-HTTP authority. Turned off only in development, where Identity runs on http://localhost.</summary>
    public bool RequireHttps { get; set; } = true;

    /// <summary>
    /// How long Identity's answer for one token may be reused. 0 (the default) asks Identity on every request, so a
    /// logout or a revoked permission takes effect immediately. A few seconds cuts the load on Identity in production.
    /// </summary>
    [Range(0, 300)]
    public int CacheSeconds { get; set; }

    public string IntrospectionEndpoint => Authority.TrimEnd('/') + IntrospectionPath;

    public bool HasAllowedScheme => !RequireHttps || Authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

/// <summary>Claim names Identity returns for a token.</summary>
public static class IdentityClaims
{
    public const string Subject = "sub";
    public const string TenantId = "tenant_id";
    public const string Role = "role";
    public const string Permission = "permission";
}
