using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

// Events carry ids, not personal data: they are stored in the outbox and may be published to other services.

public sealed record CustomerRegisteredDomainEvent(CustomerId CustomerId, Guid TenantId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerPersonalDetailsUpdatedDomainEvent(CustomerId CustomerId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerContactDetailsChangedDomainEvent(CustomerId CustomerId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerAddressAddedDomainEvent(CustomerId CustomerId, AddressId AddressId, AddressType Type, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerAddressUpdatedDomainEvent(CustomerId CustomerId, AddressId AddressId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerAddressRemovedDomainEvent(CustomerId CustomerId, AddressId AddressId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerPrimaryAddressChangedDomainEvent(CustomerId CustomerId, AddressId AddressId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerDeactivatedDomainEvent(CustomerId CustomerId, string Reason, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record CustomerReactivatedDomainEvent(CustomerId CustomerId, DateTime OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);
