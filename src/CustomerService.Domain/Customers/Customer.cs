using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// A person who holds, or may come to hold, insurance with a tenant (insurer, broker or agency).
/// Aggregate root: its addresses are changed only through the methods below.
/// </summary>
public sealed class Customer : AggregateRoot<CustomerId>
{
    public const int MaxAddresses = 10;
    public const int MaxAgeYears = 130;
    public const int DeactivationReasonMaxLength = 500;

    private readonly List<CustomerAddress> _addresses = [];

    private Customer(
        CustomerId id,
        Guid tenantId,
        PersonName name,
        DateOnly dateOfBirth,
        Gender gender,
        Email email,
        PhoneNumber? phoneNumber)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        DateOfBirth = dateOfBirth;
        Gender = gender;
        Email = email;
        PhoneNumber = phoneNumber;
        Status = CustomerStatus.Active;
    }

    private Customer()
    {
    }

    /// <summary>The owning tenant, from the Identity service. Referenced by id only.</summary>
    public Guid TenantId { get; private set; }

    public PersonName Name { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public Gender Gender { get; private set; }

    /// <summary>Unique among the tenant's customers (enforced by the application and a unique index).</summary>
    public Email Email { get; private set; } = null!;

    public PhoneNumber? PhoneNumber { get; private set; }

    public CustomerStatus Status { get; private set; }

    public DateTime? DeactivatedAt { get; private set; }

    public string? DeactivationReason { get; private set; }

    public IReadOnlyList<CustomerAddress> Addresses => _addresses.AsReadOnly();

    public CustomerAddress? PrimaryAddress => _addresses.FirstOrDefault(a => a.IsPrimary);

    public bool IsActive => Status == CustomerStatus.Active;

    public static Customer Register(
        Guid tenantId,
        PersonName name,
        DateOnly dateOfBirth,
        Gender gender,
        Email email,
        PhoneNumber? phoneNumber,
        DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("customer.tenant_required", "A customer must belong to a tenant.");
        }

        EnsureValidDateOfBirth(dateOfBirth, utcNow);

        var customer = new Customer(CustomerId.New(), tenantId, name, dateOfBirth, gender, email, phoneNumber);
        customer.RaiseDomainEvent(new CustomerRegisteredDomainEvent(customer.Id, tenantId, utcNow));
        return customer;
    }

    public void UpdatePersonalDetails(PersonName name, DateOnly dateOfBirth, Gender gender, DateTime utcNow)
    {
        EnsureActive();
        EnsureValidDateOfBirth(dateOfBirth, utcNow);

        if (Name == name && DateOfBirth == dateOfBirth && Gender == gender)
        {
            return;
        }

        Name = name;
        DateOfBirth = dateOfBirth;
        Gender = gender;
        RaiseDomainEvent(new CustomerPersonalDetailsUpdatedDomainEvent(Id, utcNow));
    }

    public void ChangeContactDetails(Email email, PhoneNumber? phoneNumber, DateTime utcNow)
    {
        EnsureActive();

        if (Email == email && PhoneNumber == phoneNumber)
        {
            return;
        }

        Email = email;
        PhoneNumber = phoneNumber;
        RaiseDomainEvent(new CustomerContactDetailsChangedDomainEvent(Id, utcNow));
    }

    /// <summary>Adds an address. The first address always becomes primary; later ones only when <paramref name="makePrimary"/> is set.</summary>
    public CustomerAddress AddAddress(AddressType type, PostalAddress address, bool makePrimary, DateTime utcNow)
    {
        EnsureActive();

        if (_addresses.Count >= MaxAddresses)
        {
            throw new DomainException("customer.too_many_addresses", $"A customer can have at most {MaxAddresses} addresses.");
        }

        var isPrimary = makePrimary || _addresses.Count == 0;
        if (isPrimary)
        {
            ClearPrimary();
        }

        var added = new CustomerAddress(AddressId.New(), type, address, isPrimary);
        _addresses.Add(added);

        RaiseDomainEvent(new CustomerAddressAddedDomainEvent(Id, added.Id, type, utcNow));
        if (isPrimary)
        {
            RaiseDomainEvent(new CustomerPrimaryAddressChangedDomainEvent(Id, added.Id, utcNow));
        }

        return added;
    }

    public void UpdateAddress(AddressId addressId, AddressType type, PostalAddress address, DateTime utcNow)
    {
        EnsureActive();
        var existing = FindAddress(addressId);

        if (existing.Type == type && existing.Address == address)
        {
            return;
        }

        existing.Change(type, address);
        RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, addressId, utcNow));
    }

    /// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
    public void RemoveAddress(AddressId addressId, DateTime utcNow)
    {
        EnsureActive();
        var existing = FindAddress(addressId);

        _addresses.Remove(existing);
        RaiseDomainEvent(new CustomerAddressRemovedDomainEvent(Id, addressId, utcNow));

        if (existing.IsPrimary && _addresses.Count > 0)
        {
            var next = _addresses[0];
            next.SetPrimary(true);
            RaiseDomainEvent(new CustomerPrimaryAddressChangedDomainEvent(Id, next.Id, utcNow));
        }
    }

    public void SetPrimaryAddress(AddressId addressId, DateTime utcNow)
    {
        EnsureActive();
        var target = FindAddress(addressId);

        if (target.IsPrimary)
        {
            return;
        }

        ClearPrimary();
        target.SetPrimary(true);
        RaiseDomainEvent(new CustomerPrimaryAddressChangedDomainEvent(Id, addressId, utcNow));
    }

    public void Deactivate(string reason, DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));
        var trimmedReason = Guard.NotEmpty(reason, "customer.deactivation_reason_invalid", "Deactivation reason", DeactivationReasonMaxLength);

        if (Status == CustomerStatus.Deactivated)
        {
            return;
        }

        Status = CustomerStatus.Deactivated;
        DeactivatedAt = utcNow;
        DeactivationReason = trimmedReason;
        RaiseDomainEvent(new CustomerDeactivatedDomainEvent(Id, trimmedReason, utcNow));
    }

    public void Reactivate(DateTime utcNow)
    {
        if (Status == CustomerStatus.Active)
        {
            return;
        }

        Status = CustomerStatus.Active;
        DeactivatedAt = null;
        DeactivationReason = null;
        RaiseDomainEvent(new CustomerReactivatedDomainEvent(Id, utcNow));
    }

    private static void EnsureValidDateOfBirth(DateOnly dateOfBirth, DateTime utcNow)
    {
        var today = DateOnly.FromDateTime(utcNow);

        if (dateOfBirth > today)
        {
            throw new DomainException("customer.date_of_birth_in_future", "Date of birth cannot be in the future.");
        }

        if (dateOfBirth < today.AddYears(-MaxAgeYears))
        {
            throw new DomainException("customer.date_of_birth_invalid", $"Date of birth cannot be more than {MaxAgeYears} years ago.");
        }
    }

    private void EnsureActive()
    {
        if (Status != CustomerStatus.Active)
        {
            throw new DomainException("customer.deactivated", "A deactivated customer cannot be changed. Reactivate it first.");
        }
    }

    private CustomerAddress FindAddress(AddressId addressId) =>
        _addresses.FirstOrDefault(a => a.Id == addressId)
        ?? throw new DomainException("customer.address_not_found", $"Address '{addressId}' does not belong to this customer.");

    private void ClearPrimary()
    {
        foreach (var address in _addresses.Where(a => a.IsPrimary))
        {
            address.SetPrimary(false);
        }
    }
}
