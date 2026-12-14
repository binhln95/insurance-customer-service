using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

// Customer domain events. They are facts that already happened, named in the past tense.
//
// They carry stable ids, the tenant, and the NAMES of changed fields, never personal data (names, emails,
// identification numbers): they are stored in the outbox, published to other services and copied into the
// audit trail. A consumer that needs current values reads the customer by id.

/// <summary>Base of every customer event: which customer, in which tenant.</summary>
public abstract record CustomerDomainEvent(CustomerId CustomerId, Guid TenantId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc)
{
    /// <summary>Why the change was made, when the operation requires one (deactivation, legal name change...).</summary>
    public virtual string? Reason => null;
}

/// <param name="AcknowledgedDuplicateOf">
/// Existing customers that duplicate detection flagged as possibly the same party, and that the caller reviewed
/// and chose to register alongside. Empty when nothing was flagged.
/// </param>
public sealed record CustomerRegisteredDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    CustomerNumber CustomerNumber,
    CustomerType CustomerType,
    IReadOnlyList<CustomerId> AcknowledgedDuplicateOf,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc);

/// <summary>The customer became <see cref="CustomerStatus.Active"/>: first activation, or reactivation from inactive.</summary>
public sealed record CustomerActivatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    CustomerStatus PreviousStatus,
    string? ReactivationReason,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc)
{
    public override string? Reason => ReactivationReason;
}

public sealed record CustomerDeactivatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    CustomerStatus PreviousStatus,
    string DeactivationReason,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc)
{
    public override string? Reason => DeactivationReason;
}

/// <summary>Individual or corporate profile fields changed. <see cref="ChangedFields"/> lists their names.</summary>
public sealed record CustomerProfileUpdatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    CustomerType CustomerType,
    IReadOnlyList<string> ChangedFields,
    string? ChangeReason,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc)
{
    public override string? Reason => ChangeReason;
}

public sealed record CustomerContactUpdatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    ContactId ContactId,
    ContactType ContactType,
    ChangeKind Change,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc);

public sealed record CustomerAddressUpdatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    AddressId AddressId,
    AddressType AddressType,
    ChangeKind Change,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc);

/// <summary>An identification record changed. Updates and removals always carry a reason.</summary>
public sealed record CustomerIdentificationUpdatedDomainEvent(
    CustomerId CustomerId,
    Guid TenantId,
    IdentificationId IdentificationId,
    IdentificationType IdentificationType,
    ChangeKind Change,
    string? ChangeReason,
    DateTime OccurredOnUtc)
    : CustomerDomainEvent(CustomerId, TenantId, OccurredOnUtc)
{
    public override string? Reason => ChangeReason;
}
