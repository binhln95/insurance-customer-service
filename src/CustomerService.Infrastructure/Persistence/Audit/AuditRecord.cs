namespace CustomerService.Infrastructure.Persistence.Audit;

/// <summary>
/// Evidence of a customer change: who did what, when and why. Written from each domain event, in the same
/// transaction as the change, so a change cannot be saved without its audit record. Never updated or deleted
/// by the service.
/// </summary>
/// <remarks>
/// Holds field names and ids, not personal data: values are not copied here, so the audit trail does not
/// widen where PII is stored. The reason is free text supplied by the caller.
/// </remarks>
public sealed class AuditRecord
{
    /// <summary>The id of the domain event that produced the record.</summary>
    public Guid Id { get; init; }

    public Guid TenantId { get; init; }

    public Guid CustomerId { get; init; }

    /// <summary>The event type, e.g. <c>CustomerDeactivated</c>.</summary>
    public string Action { get; init; } = null!;

    /// <summary>The Identity user id (token <c>sub</c>) of the caller; <c>null</c> when unknown.</summary>
    public string? ActorId { get; init; }

    public string? Reason { get; init; }

    public string[] ChangedFields { get; init; } = [];

    /// <summary>The event's data as JSON: ids, types, change kind.</summary>
    public string Details { get; init; } = "{}";

    public DateTime OccurredAt { get; init; }
}
