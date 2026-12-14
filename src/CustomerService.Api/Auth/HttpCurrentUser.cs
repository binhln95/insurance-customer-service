using CustomerService.Application.Common.Interfaces;

namespace CustomerService.Api.Auth;

/// <summary>The caller, from the claims of the validated access token.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string? UserId => accessor.HttpContext?.User.FindFirst(IdentityClaims.Subject)?.Value;

    public bool HasPermission(string permission) =>
        accessor.HttpContext?.User.HasClaim(IdentityClaims.Permission, permission) ?? false;
}
