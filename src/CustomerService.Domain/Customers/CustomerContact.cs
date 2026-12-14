using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// An email address or phone number of a <see cref="Customer"/>. At most one contact of each type is primary.
/// Changed only through the customer (the aggregate root).
/// </summary>
public sealed class CustomerContact : Entity<ContactId>
{
    internal CustomerContact(ContactId id, ContactType type, string value, bool isPrimary)
        : base(id)
    {
        Type = type;
        Value = value;
        IsPrimary = isPrimary;
    }

    private CustomerContact()
    {
    }

    public ContactType Type { get; private set; }

    /// <summary>Normalized: emails lower-cased, phone numbers in E.164 form (<c>+6561234567</c>).</summary>
    public string Value { get; private set; } = null!;

    public bool IsPrimary { get; private set; }

    /// <summary>Validates and normalizes a contact value for its type.</summary>
    public static string Normalize(ContactType type, string? value) => type switch
    {
        ContactType.Email => Email.Create(value).Value,
        ContactType.Phone => PhoneNumber.Create(value).Value,
        _ => throw new DomainException("customer.contact_type_invalid", "Unknown contact type."),
    };

    internal void ChangeValue(string value) => Value = value;

    internal void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;
}
