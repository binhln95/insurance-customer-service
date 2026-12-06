using System.Text.RegularExpressions;
using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>
/// A phone number in E.164 form (<c>+</c>, country code, subscriber number; at most 15 digits).
/// Spaces, dashes, dots and parentheses are removed on creation, so <c>+65 6123-4567</c> becomes <c>+6561234567</c>.
/// </summary>
public sealed partial record PhoneNumber
{
    public const int MaxLength = 16;

    private PhoneNumber(string value) => Value = value;

    public string Value { get; }

    public static PhoneNumber Create(string? value)
    {
        var normalized = SeparatorPattern().Replace(value ?? string.Empty, string.Empty);

        if (!E164Pattern().IsMatch(normalized))
        {
            throw new DomainException(
                "customer.phone_invalid",
                $"'{value}' is not a valid phone number. Use international format, e.g. +6561234567.");
        }

        return new PhoneNumber(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"[\s\-\.\(\)]")]
    private static partial Regex SeparatorPattern();

    [GeneratedRegex(@"^\+[1-9]\d{6,14}$")]
    private static partial Regex E164Pattern();
}
