namespace CustomerService.Domain.Customers;

public enum CustomerStatus
{
    Active,

    /// <summary>No longer usable for new business. Kept for policies, claims and audit; can be reactivated.</summary>
    Deactivated,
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
    Billing,
    Work,
}
