using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

// Strongly-typed ids: a CustomerId cannot be passed where an AddressId is expected.
// CustomerId is independent of the Identity service's UserId; a customer need not have a login.

public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}

public readonly record struct AddressId(Guid Value)
{
    public static AddressId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}

public readonly record struct ContactId(Guid Value)
{
    public static ContactId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}

public readonly record struct IdentificationId(Guid Value)
{
    public static IdentificationId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}
