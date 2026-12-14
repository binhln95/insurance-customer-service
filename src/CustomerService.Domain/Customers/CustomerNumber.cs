using System.Text.RegularExpressions;
using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// Human-readable business reference such as <c>CUS-00000042</c>, unique within the tenant and never reused.
/// Issued from a per-tenant counter, so numbers increase but may have gaps (a registration that fails after
/// taking a number does not give it back).
/// </summary>
public sealed partial record CustomerNumber
{
    public const string Prefix = "CUS-";
    public const int MinDigits = 8;
    public const int MaxLength = 20;

    private CustomerNumber(string value) => Value = value;

    public string Value { get; }

    public static CustomerNumber FromSequence(long sequence)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sequence, 1);
        return new CustomerNumber($"{Prefix}{sequence.ToString().PadLeft(MinDigits, '0')}");
    }

    public static CustomerNumber Create(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalized.Length > MaxLength || !Pattern().IsMatch(normalized))
        {
            throw new DomainException("customer.number_invalid", $"A customer number looks like {Prefix}00000001.");
        }

        return new CustomerNumber(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"^CUS-\d{8,}$")]
    private static partial Regex Pattern();
}
