namespace CustomerService.Domain.Common;

internal static class Guard
{
    public static string NotEmpty(string? value, string code, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, $"{field} is required.");
        }

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new DomainException(code, $"{field} must be at most {maxLength} characters.");
        }

        return trimmed;
    }

    /// <summary>Trims an optional value; blank becomes <c>null</c>.</summary>
    public static string? Optional(string? value, string code, string field, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : NotEmpty(value, code, field, maxLength);

    /// <summary>An ISO 3166-1 alpha-2 country code such as <c>SG</c>, upper-cased.</summary>
    public static string CountryCode(string? value, string code, string field)
    {
        var country = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (country.Length != 2 || !country.All(char.IsAsciiLetterUpper))
        {
            throw new DomainException(code, $"{field} must be a two-letter ISO 3166-1 code, e.g. SG.");
        }

        return country;
    }

    /// <summary>An optional country code; blank becomes <c>null</c>.</summary>
    public static string? OptionalCountryCode(string? value, string code, string field) =>
        string.IsNullOrWhiteSpace(value) ? null : CountryCode(value, code, field);

    /// <summary>
    /// A document or registration number: trimmed, upper-cased, with spaces, dashes, dots and slashes removed,
    /// so <c>s1234567-d</c> and <c>S 1234567 D</c> compare equal.
    /// </summary>
    public static string ReferenceNumber(string? value, string code, string field, int maxLength)
    {
        var normalized = new string((value ?? string.Empty)
            .Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '.' or '/'))
            .Select(char.ToUpperInvariant)
            .ToArray());

        if (normalized.Length == 0)
        {
            throw new DomainException(code, $"{field} is required.");
        }

        if (normalized.Length > maxLength || !normalized.All(char.IsAsciiLetterOrDigit))
        {
            // The value itself is never echoed: identification numbers must not reach logs.
            throw new DomainException(code, $"{field} must be at most {maxLength} letters and digits.");
        }

        return normalized;
    }

    public static void Utc(DateTime value, string field)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException($"{field} must be a UTC DateTime.", field);
        }
    }
}
