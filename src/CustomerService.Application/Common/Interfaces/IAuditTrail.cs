using CustomerService.Application.Common.Models;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Common.Interfaces;

/// <summary>
/// Read access to the audit trail. Records are written by persistence, in the same transaction as the change,
/// from the domain events the change raised.
/// </summary>
public interface IAuditTrail
{
    /// <summary>The customer's audit records, newest first. Tenant-scoped like every other read.</summary>
    Task<PagedResult<AuditRecordDto>> GetForCustomerAsync(CustomerId customerId, int page, int pageSize, CancellationToken cancellationToken = default);
}

/// <param name="Action">The event type, e.g. <c>CustomerDeactivated</c>.</param>
/// <param name="ActorId">Identity user id of whoever made the change; <c>null</c> if unknown.</param>
/// <param name="ChangedFields">Names of the changed fields, never their values.</param>
/// <param name="Details">The event's data as JSON (ids, types, change kind). Contains no personal data.</param>
public sealed record AuditRecordDto(
    Guid Id,
    Guid CustomerId,
    string Action,
    string? ActorId,
    string? Reason,
    IReadOnlyList<string> ChangedFields,
    string Details,
    DateTime OccurredAt);
