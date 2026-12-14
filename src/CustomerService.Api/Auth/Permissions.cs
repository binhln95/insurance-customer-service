using CustomerService.Application.Common.Security;

namespace CustomerService.Api.Auth;

/// <summary>
/// Permission codes from the Identity RBAC catalog that guard this service's operations.
/// Each is also the name of an authorization policy requiring that <c>permission</c> claim.
/// </summary>
public static class Permissions
{
    public const string CustomerRead = CustomerPermissions.Read;
    public const string CustomerCreate = CustomerPermissions.Create;
    public const string CustomerUpdate = CustomerPermissions.Update;
    public const string CustomerDeactivate = CustomerPermissions.Deactivate;

    /// <summary>Full identification numbers. Not in the Identity catalog yet.</summary>
    public const string CustomerReadSensitive = CustomerPermissions.ReadSensitive;

    public const string AuditRead = CustomerPermissions.AuditRead;

    public static IReadOnlyList<string> All => CustomerPermissions.All;
}
