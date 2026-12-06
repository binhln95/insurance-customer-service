using CustomerService.Application.Common.Exceptions;

namespace CustomerService.Application.Common.Interfaces;

/// <summary>
/// The tenant the current request acts for, taken from the caller's access token.
/// Persistence filters every query by it, so one tenant can never read another's customers.
/// </summary>
public interface ITenantContext
{
    /// <summary><c>null</c> when the caller has no tenant (anonymous, or a token without <c>tenant_id</c>).</summary>
    Guid? TenantId { get; }
}

public static class TenantContextExtensions
{
    public static Guid RequireTenantId(this ITenantContext context) =>
        context.TenantId ?? throw new ForbiddenException("TENANT_REQUIRED", "The access token does not identify a tenant.");
}
