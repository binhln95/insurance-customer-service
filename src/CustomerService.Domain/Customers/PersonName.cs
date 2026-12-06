using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>A person's legal name. First and last names are required; the middle name is optional.</summary>
public sealed record PersonName
{
    public const int PartMaxLength = 100;

    private PersonName(string firstName, string? middleName, string lastName)
    {
        FirstName = firstName;
        MiddleName = middleName;
        LastName = lastName;
    }

    public string FirstName { get; }

    public string? MiddleName { get; }

    public string LastName { get; }

    public string FullName => MiddleName is null ? $"{FirstName} {LastName}" : $"{FirstName} {MiddleName} {LastName}";

    public static PersonName Create(string? firstName, string? middleName, string? lastName) =>
        new(
            Guard.NotEmpty(firstName, "customer.first_name_invalid", "First name", PartMaxLength),
            Guard.Optional(middleName, "customer.middle_name_invalid", "Middle name", PartMaxLength),
            Guard.NotEmpty(lastName, "customer.last_name_invalid", "Last name", PartMaxLength));

    public override string ToString() => FullName;
}
