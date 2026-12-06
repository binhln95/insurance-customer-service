using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId New() => new(Uuid7.NewGuid());

    public override string ToString() => Value.ToString();
}
