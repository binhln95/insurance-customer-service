using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>The profile of a <see cref="CustomerType.Corporate"/> customer: a legal entity or organization.</summary>
public sealed record CorporateProfile
{
    public const int NameMaxLength = 200;
    public const int RegistrationNumberMaxLength = 50;
    public const int TaxIdentificationNumberMaxLength = 50;

    private CorporateProfile(
        string legalName,
        string? tradingName,
        string registrationNumber,
        string registrationCountry,
        string? taxIdentificationNumber,
        DateOnly? incorporationDate)
    {
        LegalName = legalName;
        TradingName = tradingName;
        RegistrationNumber = registrationNumber;
        RegistrationCountry = registrationCountry;
        TaxIdentificationNumber = taxIdentificationNumber;
        IncorporationDate = incorporationDate;
    }

    // Required by EF Core, which sets the properties directly.
    private CorporateProfile()
    {
    }

    /// <summary>The registered legal name.</summary>
    public string LegalName { get; private set; } = null!;

    /// <summary>The name the business trades under, when it differs from the legal name.</summary>
    public string? TradingName { get; private set; }

    /// <summary>Business registration number, normalized (upper-case, no spaces or dashes). Unique per country within the tenant.</summary>
    public string RegistrationNumber { get; private set; } = null!;

    /// <summary>ISO 3166-1 alpha-2 code of the country where the business is registered.</summary>
    public string RegistrationCountry { get; private set; } = null!;

    /// <summary>Tax identification number, normalized like <see cref="RegistrationNumber"/>. Optional.</summary>
    public string? TaxIdentificationNumber { get; private set; }

    public DateOnly? IncorporationDate { get; private set; }

    public static CorporateProfile Create(
        string? legalName,
        string? tradingName,
        string? registrationNumber,
        string? registrationCountry,
        string? taxIdentificationNumber,
        DateOnly? incorporationDate,
        DateTime utcNow)
    {
        Guard.Utc(utcNow, nameof(utcNow));

        if (incorporationDate > DateOnly.FromDateTime(utcNow))
        {
            throw new DomainException("customer.incorporation_date_in_future", "Incorporation date cannot be in the future.");
        }

        return new CorporateProfile(
            Guard.NotEmpty(legalName, "customer.legal_name_invalid", "Legal name", NameMaxLength),
            Guard.Optional(tradingName, "customer.trading_name_invalid", "Trading name", NameMaxLength),
            Guard.ReferenceNumber(registrationNumber, "customer.registration_number_invalid", "Registration number", RegistrationNumberMaxLength),
            Guard.CountryCode(registrationCountry, "customer.registration_country_invalid", "Registration country"),
            string.IsNullOrWhiteSpace(taxIdentificationNumber)
                ? null
                : Guard.ReferenceNumber(taxIdentificationNumber, "customer.tax_id_invalid", "Tax identification number", TaxIdentificationNumberMaxLength),
            incorporationDate);
    }

    internal IReadOnlyList<string> ChangedFields(CorporateProfile other)
    {
        var changed = new List<string>();
        if (LegalName != other.LegalName) changed.Add("legalName");
        if (TradingName != other.TradingName) changed.Add("tradingName");
        if (RegistrationNumber != other.RegistrationNumber) changed.Add("registrationNumber");
        if (RegistrationCountry != other.RegistrationCountry) changed.Add("registrationCountry");
        if (TaxIdentificationNumber != other.TaxIdentificationNumber) changed.Add("taxIdentificationNumber");
        if (IncorporationDate != other.IncorporationDate) changed.Add("incorporationDate");
        return changed;
    }

    /// <summary>The legal identity of the business: changing it needs a reason.</summary>
    internal static bool IsHighImpact(string field) =>
        field is "legalName" or "registrationNumber" or "registrationCountry" or "taxIdentificationNumber";
}
