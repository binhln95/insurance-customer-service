namespace CustomerService.Application.Common.Interfaces;

/// <summary>
/// The caller of the current request, from the validated access token. <see cref="UserId"/> is the Identity
/// service's user id (the token's <c>sub</c>), recorded as the actor in the audit trail. It is never a CustomerId.
/// </summary>
public interface ICurrentUser
{
    /// <summary><c>null</c> for anonymous callers and background work.</summary>
    string? UserId { get; }

    bool HasPermission(string permission);
}
