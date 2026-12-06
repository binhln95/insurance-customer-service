using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>A postal address. <see cref="CountryCode"/> is an ISO 3166-1 alpha-2 code such as <c>SG</c> or <c>VN</c>.</summary>
public sealed record PostalAddress
{
    public const int LineMaxLength = 200;
    public const int CityMaxLength = 100;
    public const int RegionMaxLength = 100;
    public const int PostalCodeMaxLength = 20;

    private PostalAddress(string line1, string? line2, string city, string? region, string? postalCode, string countryCode)
    {
        Line1 = line1;
        Line2 = line2;
        City = city;
        Region = region;
        PostalCode = postalCode;
        CountryCode = countryCode;
    }

    public string Line1 { get; }

    public string? Line2 { get; }

    public string City { get; }

    /// <summary>State, province or region, where the country uses one.</summary>
    public string? Region { get; }

    public string? PostalCode { get; }

    public string CountryCode { get; }

    public static PostalAddress Create(
        string? line1,
        string? line2,
        string? city,
        string? region,
        string? postalCode,
        string? countryCode)
    {
        var country = countryCode?.Trim().ToUpperInvariant() ?? string.Empty;
        if (country.Length != 2 || !country.All(char.IsAsciiLetterUpper))
        {
            throw new DomainException("address.country_invalid", "Country must be a two-letter ISO 3166-1 code, e.g. SG.");
        }

        return new PostalAddress(
            Guard.NotEmpty(line1, "address.line1_invalid", "Address line 1", LineMaxLength),
            Guard.Optional(line2, "address.line2_invalid", "Address line 2", LineMaxLength),
            Guard.NotEmpty(city, "address.city_invalid", "City", CityMaxLength),
            Guard.Optional(region, "address.region_invalid", "Region", RegionMaxLength),
            Guard.Optional(postalCode, "address.postal_code_invalid", "Postal code", PostalCodeMaxLength),
            country);
    }
}
