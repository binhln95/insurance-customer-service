namespace CustomerService.Domain.Customers;

/// <summary>
/// What kind of party the customer is. Insurance roles (policyholder, insured, beneficiary, payer, claimant...)
/// are not customer types: they belong to the Policy and Claims contexts, which reference the customer by id.
/// </summary>
public enum CustomerType
{
    /// <summary>A natural person.</summary>
    Individual,

    /// <summary>A legal entity or organization.</summary>
    Corporate,
}

/// <summary>Lifecycle: <c>Registered</c> → <c>Active</c> → <c>Inactive</c>, with reactivation back to <c>Active</c>.</summary>
public enum CustomerStatus
{
    /// <summary>Created and validated, but not yet usable in business processes that need an active customer.</summary>
    Registered,

    /// <summary>Usable in business processes.</summary>
    Active,

    /// <summary>Deactivated. Not deleted: policies, claims and audit still refer to it. Read-only until reactivated.</summary>
    Inactive,
}

public enum Gender
{
    Unspecified,
    Male,
    Female,
    Other,
}

public enum AddressType
{
    Residential,
    Mailing,

    /// <summary>A corporate customer's registered (legal) address.</summary>
    Registered,
    Billing,
    Work,
    Other,
}

public enum ContactType
{
    Email,
    Phone,
}

public enum IdentificationType
{
    NationalId,
    Passport,
    DrivingLicence,
    ResidencePermit,
    Other,
}

/// <summary>What happened to a contact, address or identification, as reported in events and the audit trail.</summary>
public enum ChangeKind
{
    Added,
    Updated,
    Removed,
    PrimaryChanged,
}
