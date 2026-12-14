using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

// Fields as sent by a client. Converted to domain value objects, which validate and normalize them.

public sealed record AddressInput(
    AddressType Type,
    string Line1,
    string? Line2,
    string City,
    string? Region,
    string? PostalCode,
    string CountryCode)
{
    public PostalAddress ToPostalAddress() => PostalAddress.Create(Line1, Line2, City, Region, PostalCode, CountryCode);
}

/// <param name="Value">An email address, or a phone number in international format (+6561234567).</param>
public sealed record ContactInput(ContactType Type, string Value);

public sealed record IdentificationInput(IdentificationType Type, string Number, string IssuingCountry, DateOnly? ExpiryDate);
