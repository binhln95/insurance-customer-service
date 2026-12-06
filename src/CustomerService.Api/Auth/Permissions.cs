namespace CustomerService.Api.Auth;

/// <summary>
/// Permission codes from the Identity RBAC catalog that guard this service's operations.
/// Each is also the name of an authorization policy requiring that <c>permission</c> claim.
/// </summary>
public static class Permissions
{
    public const string CustomerRead = "customer:read";
    public const string CustomerCreate = "customer:create";
    public const string CustomerUpdate = "customer:update";
    public const string CustomerDeactivate = "customer:deactivate";

    public static readonly IReadOnlyList<string> All = [CustomerRead, CustomerCreate, CustomerUpdate, CustomerDeactivate];
}
