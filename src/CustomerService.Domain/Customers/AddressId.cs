using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

public readonly record struct AddressId(Guid Value)
{
    public static AddressId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}

