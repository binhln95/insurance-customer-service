using CustomerService.Application.Common.Interfaces;

namespace CustomerService.Api.Auth;

/// <summary>Reads the tenant from the <c>tenant_id</c> claim of the validated access token.</summary>
internal sealed class HttpTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    public Guid? TenantId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(IdentityClaims.TenantId)?.Value, out var id) ? id : null;
}
