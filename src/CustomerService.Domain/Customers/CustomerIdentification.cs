using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// An identity document of a <see cref="Customer"/> (national id, passport...). Only the document's details are
/// stored here, not a scan of it. The number is sensitive: it is masked in responses for callers without the
/// permission to see it, and it is never logged or put in events.
/// </summary>
public sealed class CustomerIdentification : Entity<IdentificationId>
{
    public const int NumberMaxLength = 50;

    internal CustomerIdentification(IdentificationId id, IdentificationType type, string number, string issuingCountry, DateOnly? expiryDate)
        : base(id)
    {
        Type = type;
        Number = number;
        IssuingCountry = issuingCountry;
        ExpiryDate = expiryDate;
    }

    private CustomerIdentification()
    {
    }

    public IdentificationType Type { get; private set; }

    /// <summary>Normalized: upper-case letters and digits only. Unique per type and issuing country within the tenant.</summary>
    public string Number { get; private set; } = null!;

    /// <summary>ISO 3166-1 alpha-2 code of the issuing country.</summary>
    public string IssuingCountry { get; private set; } = null!;

    public DateOnly? ExpiryDate { get; private set; }

    /// <summary>The number with all but its last four characters hidden, e.g. <c>*****567D</c>.</summary>
    public string MaskedNumber => Mask(Number);

    public bool IsExpiredOn(DateOnly date) => ExpiryDate < date;

    public static string Mask(string number) =>
        number.Length <= 4 ? new string('*', number.Length) : new string('*', number.Length - 4) + number[^4..];

    public static string NormalizeNumber(string? number) =>
        Guard.ReferenceNumber(number, "customer.identification_number_invalid", "Identification number", NumberMaxLength);

    internal bool IsSameDocument(IdentificationType type, string number, string issuingCountry) =>
        Type == type && Number == number && IssuingCountry == issuingCountry;

    internal void Change(string number, string issuingCountry, DateOnly? expiryDate)
    {
        Number = number;
        IssuingCountry = issuingCountry;
        ExpiryDate = expiryDate;
    }
}
