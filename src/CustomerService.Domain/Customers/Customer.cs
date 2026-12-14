using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// The business identity of an individual or a corporate customer of a tenant (insurer, broker or agency).
/// Aggregate root: its profile, contacts, addresses and identifications change only through the methods below,
/// which enforce the lifecycle and the invariants in one consistency boundary.
/// </summary>
/// <remarks>
/// Lifecycle: <see cref="CustomerStatus.Registered"/> → <see cref="Activate"/> → <see cref="CustomerStatus.Active"/>
/// → <see cref="Deactivate"/> → <see cref="CustomerStatus.Inactive"/> → <see cref="Reactivate"/> → Active.
/// A customer is never deleted. An inactive customer is read-only.
/// An active customer always has at least one contact and one address (corporate: a registered address).
/// </remarks>
public sealed class Customer : AggregateRoot<CustomerId>
{
    public const int MaxContacts = 10;
    public const int MaxAddresses = 10;
    public const int MaxIdentifications = 10;
    public const int ReasonMaxLength = 500;
    public const int DisplayNameMaxLength = 302; // first + middle + last name with spaces

    private readonly List<CustomerContact> _contacts = [];
    private readonly List<CustomerAddress> _addresses = [];
    private readonly List<CustomerIdentification> _identifications = [];

    private Customer(CustomerId id, Guid tenantId, CustomerNumber number, CustomerType type)
        : base(id)
    {
        TenantId = tenantId;
        Number = number;
        Type = type;
        Status = CustomerStatus.Registered;
    }

    private Customer()
    {
    }

    /// <summary>The owning tenant, from the Identity service. Referenced by id only.</summary>
    public Guid TenantId { get; private set; }

    public CustomerNumber Number { get; private set; } = null!;

    public CustomerType Type { get; private set; }

    /// <summary>Set when <see cref="Type"/> is <see cref="CustomerType.Individual"/>, otherwise <c>null</c>.</summary>
    public IndividualProfile? Individual { get; private set; }

    /// <summary>Set when <see cref="Type"/> is <see cref="CustomerType.Corporate"/>, otherwise <c>null</c>.</summary>
    public CorporateProfile? Corporate { get; private set; }

    /// <summary>Full name of an individual, legal name of a corporate customer. Kept for sorting and search.</summary>
    public string DisplayName { get; private set; } = null!;

    public CustomerStatus Status { get; private set; }

    public DateTime? ActivatedAt { get; private set; }

    public DateTime? DeactivatedAt { get; private set; }

    public string? DeactivationReason { get; private set; }

    public IReadOnlyList<CustomerContact> Contacts => _contacts.AsReadOnly();

    public IReadOnlyList<CustomerAddress> Addresses => _addresses.AsReadOnly();

    public IReadOnlyList<CustomerIdentification> Identifications => _identifications.AsReadOnly();

    public CustomerAddress? PrimaryAddress => _addresses.FirstOrDefault(a => a.IsPrimary);

    /// <summary>Only an active customer may be used by processes that require one. Never infer it from anything else.</summary>
    public bool IsActive => Status == CustomerStatus.Active;

    public CustomerContact? PrimaryContact(ContactType type) => _contacts.FirstOrDefault(c => c.Type == type && c.IsPrimary);

    // ---- Registration ---------------------------------------------------------------------------

    /// <param name="acknowledgedDuplicateOf">Possible duplicates the caller reviewed and accepted; recorded in the event and audit trail.</param>
    public static Customer RegisterIndividual(
        Guid tenantId,
        CustomerNumber number,
        IndividualProfile profile,
        DateTime utcNow,
        IReadOnlyList<CustomerId>? acknowledgedDuplicateOf = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var customer = Create(tenantId, number, CustomerType.Individual, utcNow);
        customer.Individual = profile;
        customer.DisplayName = profile.Name.FullName;
        customer.RaiseRegistered(acknowledgedDuplicateOf, utcNow);
        return customer;
    }

    /// <param name="acknowledgedDuplicateOf">Possible duplicates the caller reviewed and accepted; recorded in the event and audit trail.</param>
    public static Customer RegisterCorporate(
        Guid tenantId,
        CustomerNumber number,
        CorporateProfile profile,
        DateTime utcNow,
        IReadOnlyList<CustomerId>? acknowledgedDuplicateOf = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var customer = Create(tenantId, number, CustomerType.Corporate, utcNow);
        customer.Corporate = profile;
        customer.DisplayName = profile.LegalName;
        customer.RaiseRegistered(acknowledgedDuplicateOf, utcNow);
        return customer;
    }

    // ---- Profile --------------------------------------------------------------------------------

    /// <summary>
    /// Replaces the individual profile. A change to the legal name or date of birth needs a <paramref name="reason"/>,
    /// which is kept in the audit trail.
    /// </summary>
    public void UpdateIndividualProfile(IndividualProfile profile, string? reason, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(profile);
        EnsureNotInactive();
        EnsureType(CustomerType.Individual);

        var changed = Individual!.ChangedFields(profile);
        if (changed.Count == 0)
        {
            return;
        }

        var trimmedReason = RequireReasonIf(changed.Any(IndividualProfile.IsHighImpact), reason, "Changing the legal name or date of birth");
        Individual = profile;
        DisplayName = profile.Name.FullName;
        RaiseDomainEvent(new CustomerProfileUpdatedDomainEvent(Id, TenantId, Type, changed, trimmedReason, utcNow));
    }

    /// <summary>
    /// Replaces the corporate profile. A change to the legal name, registration or tax number needs a
    /// <paramref name="reason"/>, which is kept in the audit trail.
    /// </summary>
    public void UpdateCorporateProfile(CorporateProfile profile, string? reason, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(profile);
        EnsureNotInactive();
        EnsureType(CustomerType.Corporate);

        var changed = Corporate!.ChangedFields(profile);
        if (changed.Count == 0)
        {
            return;
        }

        var trimmedReason = RequireReasonIf(changed.Any(CorporateProfile.IsHighImpact), reason, "Changing the legal name, registration or tax number");
        Corporate = profile;
        DisplayName = profile.LegalName;
        RaiseDomainEvent(new CustomerProfileUpdatedDomainEvent(Id, TenantId, Type, changed, trimmedReason, utcNow));
    }

    // ---- Lifecycle ------------------------------------------------------------------------------

    /// <summary>Registered → Active. Requires at least one contact and one address (corporate: a registered address).</summary>
    public void Activate(DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));
        switch (Status)
        {
            case CustomerStatus.Active:
                return;
            case CustomerStatus.Inactive:
                throw new DomainException("customer.inactive", "An inactive customer is reactivated, not activated. Use reactivate with a reason.");
        }

        EnsureActivationRequirements();
        Status = CustomerStatus.Active;
        ActivatedAt = utcNow;
        RaiseDomainEvent(new CustomerActivatedDomainEvent(Id, TenantId, CustomerStatus.Registered, null, utcNow));
    }

    /// <summary>
    /// Registered or Active → Inactive. Not a deletion: the record stays for policies, claims and audit,
    /// and existing policies are not affected.
    /// </summary>
    public void Deactivate(string reason, DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));
        var trimmedReason = Guard.NotEmpty(reason, "customer.reason_required", "Deactivation reason", ReasonMaxLength);

        if (Status == CustomerStatus.Inactive)
        {
            return;
        }

        var previous = Status;
        Status = CustomerStatus.Inactive;
        DeactivatedAt = utcNow;
        DeactivationReason = trimmedReason;
        RaiseDomainEvent(new CustomerDeactivatedDomainEvent(Id, TenantId, previous, trimmedReason, utcNow));
    }

    /// <summary>
    /// Inactive → Active. Business rule: reactivation is allowed, but only explicitly, with a reason,
    /// and only if the customer still meets the activation requirements.
    /// </summary>
    public void Reactivate(string reason, DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));
        var trimmedReason = Guard.NotEmpty(reason, "customer.reason_required", "Reactivation reason", ReasonMaxLength);

        if (Status != CustomerStatus.Inactive)
        {
            throw new DomainException("customer.not_inactive", "Only an inactive customer can be reactivated.");
        }

        EnsureActivationRequirements();
        Status = CustomerStatus.Active;
        ActivatedAt = utcNow;
        DeactivatedAt = null;
        DeactivationReason = null;
        RaiseDomainEvent(new CustomerActivatedDomainEvent(Id, TenantId, CustomerStatus.Inactive, trimmedReason, utcNow));
    }

    // ---- Contacts -------------------------------------------------------------------------------

    /// <summary>Adds an email or phone. The first contact of a type becomes primary; later ones only when <paramref name="makePrimary"/> is set.</summary>
    public CustomerContact AddContact(ContactType type, string value, bool makePrimary, DateTime utcNow)
    {
        EnsureNotInactive();
        var normalized = CustomerContact.Normalize(type, value);

        if (_contacts.Count >= MaxContacts)
        {
            throw new DomainException("customer.too_many_contacts", $"A customer can have at most {MaxContacts} contacts.");
        }

        if (_contacts.Any(c => c.Type == type && c.Value == normalized))
        {
            throw new DomainException("customer.contact_duplicate", "The customer already has this contact.");
        }

        var isPrimary = makePrimary || !_contacts.Any(c => c.Type == type);
        if (isPrimary)
        {
            ClearPrimaryContact(type);
        }

        var added = new CustomerContact(ContactId.New(), type, normalized, isPrimary);
        _contacts.Add(added);
        RaiseDomainEvent(new CustomerContactUpdatedDomainEvent(Id, TenantId, added.Id, type, ChangeKind.Added, utcNow));
        return added;
    }

    public void UpdateContact(ContactId contactId, string value, DateTime utcNow)
    {
        EnsureNotInactive();
        var contact = FindContact(contactId);
        var normalized = CustomerContact.Normalize(contact.Type, value);

        if (contact.Value == normalized)
        {
            return;
        }

        if (_contacts.Any(c => c.Id != contactId && c.Type == contact.Type && c.Value == normalized))
        {
            throw new DomainException("customer.contact_duplicate", "The customer already has this contact.");
        }

        contact.ChangeValue(normalized);
        RaiseDomainEvent(new CustomerContactUpdatedDomainEvent(Id, TenantId, contactId, contact.Type, ChangeKind.Updated, utcNow));
    }

    /// <summary>Removes a contact. If it was primary, the oldest remaining contact of its type becomes primary.</summary>
    public void RemoveContact(ContactId contactId, DateTime utcNow)
    {
        EnsureNotInactive();
        var contact = FindContact(contactId);

        if (IsActive && _contacts.Count == 1)
        {
            throw new DomainException("customer.contact_required", "An active customer must keep at least one contact.");
        }

        _contacts.Remove(contact);
        RaiseDomainEvent(new CustomerContactUpdatedDomainEvent(Id, TenantId, contactId, contact.Type, ChangeKind.Removed, utcNow));

        if (contact.IsPrimary && _contacts.FirstOrDefault(c => c.Type == contact.Type) is { } next)
        {
            next.SetPrimary(true);
            RaiseDomainEvent(new CustomerContactUpdatedDomainEvent(Id, TenantId, next.Id, next.Type, ChangeKind.PrimaryChanged, utcNow));
        }
    }

    public void SetPrimaryContact(ContactId contactId, DateTime utcNow)
    {
        EnsureNotInactive();
        var contact = FindContact(contactId);

        if (contact.IsPrimary)
        {
            return;
        }

        ClearPrimaryContact(contact.Type);
        contact.SetPrimary(true);
        RaiseDomainEvent(new CustomerContactUpdatedDomainEvent(Id, TenantId, contactId, contact.Type, ChangeKind.PrimaryChanged, utcNow));
    }

    // ---- Addresses ------------------------------------------------------------------------------

    /// <summary>Adds an address. The first address always becomes primary; later ones only when <paramref name="makePrimary"/> is set.</summary>
    public CustomerAddress AddAddress(AddressType type, PostalAddress address, bool makePrimary, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(address);
        EnsureNotInactive();
        EnsureDefined(type, "customer.address_type_invalid", "address type");

        if (_addresses.Count >= MaxAddresses)
        {
            throw new DomainException("customer.too_many_addresses", $"A customer can have at most {MaxAddresses} addresses.");
        }

        var isPrimary = makePrimary || _addresses.Count == 0;
        if (isPrimary)
        {
            ClearPrimaryAddress();
        }

        var added = new CustomerAddress(AddressId.New(), type, address, isPrimary);
        _addresses.Add(added);
        RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, TenantId, added.Id, type, ChangeKind.Added, utcNow));
        return added;
    }

    public void UpdateAddress(AddressId addressId, AddressType type, PostalAddress address, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(address);
        EnsureNotInactive();
        EnsureDefined(type, "customer.address_type_invalid", "address type");
        var existing = FindAddress(addressId);

        if (existing.Type == type && existing.Address == address)
        {
            return;
        }

        if (type != AddressType.Registered && IsOnlyRequiredRegisteredAddress(existing))
        {
            throw new DomainException("customer.registered_address_required", "An active corporate customer must keep a registered address.");
        }

        existing.Change(type, address);
        RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, TenantId, addressId, type, ChangeKind.Updated, utcNow));
    }

    /// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
    public void RemoveAddress(AddressId addressId, DateTime utcNow)
    {
        EnsureNotInactive();
        var existing = FindAddress(addressId);

        if (IsActive && _addresses.Count == 1)
        {
            throw new DomainException("customer.address_required", "An active customer must keep at least one address.");
        }

        if (IsOnlyRequiredRegisteredAddress(existing))
        {
            throw new DomainException("customer.registered_address_required", "An active corporate customer must keep a registered address.");
        }

        _addresses.Remove(existing);
        RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, TenantId, addressId, existing.Type, ChangeKind.Removed, utcNow));

        if (existing.IsPrimary && _addresses.Count > 0)
        {
            var next = _addresses[0];
            next.SetPrimary(true);
            RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, TenantId, next.Id, next.Type, ChangeKind.PrimaryChanged, utcNow));
        }
    }

    public void SetPrimaryAddress(AddressId addressId, DateTime utcNow)
    {
        EnsureNotInactive();
        var target = FindAddress(addressId);

        if (target.IsPrimary)
        {
            return;
        }

        ClearPrimaryAddress();
        target.SetPrimary(true);
        RaiseDomainEvent(new CustomerAddressUpdatedDomainEvent(Id, TenantId, addressId, target.Type, ChangeKind.PrimaryChanged, utcNow));
    }

    // ---- Identifications ------------------------------------------------------------------------

    /// <summary>Records an identity document. The same document (type, number, issuing country) cannot be recorded twice.</summary>
    public CustomerIdentification AddIdentification(IdentificationType type, string number, string issuingCountry, DateOnly? expiryDate, DateTime utcNow)
    {
        EnsureNotInactive();
        EnsureDefined(type, "customer.identification_type_invalid", "identification type");
        var normalized = CustomerIdentification.NormalizeNumber(number);
        var country = Guard.CountryCode(issuingCountry, "customer.issuing_country_invalid", "Issuing country");

        if (_identifications.Count >= MaxIdentifications)
        {
            throw new DomainException("customer.too_many_identifications", $"A customer can have at most {MaxIdentifications} identifications.");
        }

        if (_identifications.Any(i => i.IsSameDocument(type, normalized, country)))
        {
            throw new DomainException("customer.identification_duplicate", "The customer already has this identification.");
        }

        var added = new CustomerIdentification(IdentificationId.New(), type, normalized, country, expiryDate);
        _identifications.Add(added);
        RaiseDomainEvent(new CustomerIdentificationUpdatedDomainEvent(Id, TenantId, added.Id, type, ChangeKind.Added, null, utcNow));
        return added;
    }

    /// <summary>Corrects an identification record. Identification details are high-impact: a reason is required.</summary>
    public void UpdateIdentification(IdentificationId identificationId, string number, string issuingCountry, DateOnly? expiryDate, string reason, DateTime utcNow)
    {
        EnsureNotInactive();
        var existing = FindIdentification(identificationId);
        var normalized = CustomerIdentification.NormalizeNumber(number);
        var country = Guard.CountryCode(issuingCountry, "customer.issuing_country_invalid", "Issuing country");
        var trimmedReason = Guard.NotEmpty(reason, "customer.reason_required", "Reason for changing an identification", ReasonMaxLength);

        if (existing.Number == normalized && existing.IssuingCountry == country && existing.ExpiryDate == expiryDate)
        {
            return;
        }

        if (_identifications.Any(i => i.Id != identificationId && i.IsSameDocument(existing.Type, normalized, country)))
        {
            throw new DomainException("customer.identification_duplicate", "The customer already has this identification.");
        }

        existing.Change(normalized, country, expiryDate);
        RaiseDomainEvent(new CustomerIdentificationUpdatedDomainEvent(Id, TenantId, identificationId, existing.Type, ChangeKind.Updated, trimmedReason, utcNow));
    }

    public void RemoveIdentification(IdentificationId identificationId, string reason, DateTime utcNow)
    {
        EnsureNotInactive();
        var existing = FindIdentification(identificationId);
        var trimmedReason = Guard.NotEmpty(reason, "customer.reason_required", "Reason for removing an identification", ReasonMaxLength);

        _identifications.Remove(existing);
        RaiseDomainEvent(new CustomerIdentificationUpdatedDomainEvent(Id, TenantId, identificationId, existing.Type, ChangeKind.Removed, trimmedReason, utcNow));
    }

    // ---- Helpers --------------------------------------------------------------------------------

    private static Customer Create(Guid tenantId, CustomerNumber number, CustomerType type, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(number);
        Guard.Utc(utcNow, nameof(utcNow));
        if (tenantId == Guid.Empty)
        {
            throw new DomainException("customer.tenant_required", "A customer must belong to a tenant.");
        }

        return new Customer(CustomerId.New(), tenantId, number, type);
    }

    private void RaiseRegistered(IReadOnlyList<CustomerId>? acknowledgedDuplicateOf, DateTime utcNow) =>
        RaiseDomainEvent(new CustomerRegisteredDomainEvent(Id, TenantId, Number, Type, acknowledgedDuplicateOf ?? [], utcNow));

    private void EnsureActivationRequirements()
    {
        var missing = new List<string>();
        if (_contacts.Count == 0)
        {
            missing.Add("a contact (email or phone)");
        }

        if (_addresses.Count == 0)
        {
            missing.Add("an address");
        }
        else if (Type == CustomerType.Corporate && !_addresses.Any(a => a.Type == AddressType.Registered))
        {
            missing.Add("a registered address");
        }

        if (missing.Count > 0)
        {
            throw new DomainException("customer.activation_requirements_not_met", $"To be active, the customer needs {string.Join(" and ", missing)}.");
        }
    }

    private bool IsOnlyRequiredRegisteredAddress(CustomerAddress address) =>
        IsActive
        && Type == CustomerType.Corporate
        && address.Type == AddressType.Registered
        && _addresses.Count(a => a.Type == AddressType.Registered) == 1;

    private void EnsureNotInactive()
    {
        if (Status == CustomerStatus.Inactive)
        {
            throw new DomainException("customer.inactive", "An inactive customer cannot be changed. Reactivate it first.");
        }
    }

    private void EnsureType(CustomerType expected)
    {
        if (Type != expected)
        {
            throw new DomainException("customer.type_mismatch", $"This operation applies to {expected.ToString().ToLowerInvariant()} customers only.");
        }
    }

    private static void EnsureDefined<TEnum>(TEnum value, string code, string what)
        where TEnum : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new DomainException(code, $"Unknown {what}.");
        }
    }

    private static string? RequireReasonIf(bool required, string? reason, string what)
    {
        if (required)
        {
            return Guard.NotEmpty(reason, "customer.reason_required", $"{what} requires a reason; the reason", ReasonMaxLength);
        }

        return Guard.Optional(reason, "customer.reason_required", "Reason", ReasonMaxLength);
    }

    private CustomerContact FindContact(ContactId contactId) =>
        _contacts.FirstOrDefault(c => c.Id == contactId)
        ?? throw new DomainException("customer.contact_not_found", $"Contact '{contactId}' does not belong to this customer.");

    private CustomerAddress FindAddress(AddressId addressId) =>
        _addresses.FirstOrDefault(a => a.Id == addressId)
        ?? throw new DomainException("customer.address_not_found", $"Address '{addressId}' does not belong to this customer.");

    private CustomerIdentification FindIdentification(IdentificationId identificationId) =>
        _identifications.FirstOrDefault(i => i.Id == identificationId)
        ?? throw new DomainException("customer.identification_not_found", $"Identification '{identificationId}' does not belong to this customer.");

    private void ClearPrimaryContact(ContactType type)
    {
        foreach (var contact in _contacts.Where(c => c.Type == type && c.IsPrimary))
        {
            contact.SetPrimary(false);
        }
    }

    private void ClearPrimaryAddress()
    {
        foreach (var address in _addresses.Where(a => a.IsPrimary))
        {
            address.SetPrimary(false);
        }
    }
}
