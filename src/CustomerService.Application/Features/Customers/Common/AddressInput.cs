using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

/// <summary>Address fields as sent by a client. Converted to the <see cref="PostalAddress"/> value object, which validates them.</summary>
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
