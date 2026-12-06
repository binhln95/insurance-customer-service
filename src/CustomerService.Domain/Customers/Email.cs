using System.Net.Mail;
using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>A syntactically valid email address, trimmed and lower-cased.</summary>
public sealed record Email
{
    public const int MaxLength = 254;

    private Email(string value) => Value = value;

    public string Value { get; }

    public static Email Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;

        if (normalized.Length is 0 or > MaxLength
            || !MailAddress.TryCreate(normalized, out var parsed)
            || parsed.Address != normalized
            || !parsed.Host.Contains('.'))
        {
            throw new DomainException("customer.email_invalid", $"'{value}' is not a valid email address.");
        }

        return new Email(normalized);
    }

    public override string ToString() => Value;
}
