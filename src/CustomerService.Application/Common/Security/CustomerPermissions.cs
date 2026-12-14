namespace CustomerService.Application.Common.Security;

/// <summary>
/// Permission codes, from the Identity service's RBAC catalog, that guard this service.
/// The API turns each into an authorization policy; use cases check the data-level ones directly.
/// </summary>
public static class CustomerPermissions
{
    public const string Read = "customer:read";
    public const string Create = "customer:create";
    public const string Update = "customer:update";
    public const string Deactivate = "customer:deactivate";

    /// <summary>
    /// See full identification numbers and search by them. Without it, callers get masked numbers only.
    /// Not yet in the Identity catalog: until it is added there, only local development (Auth:Disabled) has it.
    /// </summary>
    public const string ReadSensitive = "customer:read_sensitive";

    /// <summary>Read the audit trail. Defined by the Identity catalog for every service.</summary>
    public const string AuditRead = "audit:read";

    public static readonly IReadOnlyList<string> All = [Read, Create, Update, Deactivate, ReadSensitive, AuditRead];
}
