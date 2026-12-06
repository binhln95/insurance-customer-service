using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>One address of a <see cref="Customer"/>. Changed only through the customer (the aggregate root).</summary>
public sealed class CustomerAddress : Entity<AddressId>
{
    internal CustomerAddress(AddressId id, AddressType type, PostalAddress address, bool isPrimary)
        : base(id)
    {
        Type = type;
        Address = address;
        IsPrimary = isPrimary;
    }

    private CustomerAddress()
    {
    }

    public AddressType Type { get; private set; }

    public PostalAddress Address { get; private set; } = null!;

    /// <summary>The customer's main address. Exactly one address is primary whenever the customer has any.</summary>
    public bool IsPrimary { get; private set; }

    internal void Change(AddressType type, PostalAddress address)
    {
        Type = type;
        Address = address;
    }

    internal void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;
}
