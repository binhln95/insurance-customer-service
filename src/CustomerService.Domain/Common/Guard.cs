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

    public static void Utc(DateTime value, string field)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException($"{field} must be a UTC DateTime.", field);
        }
    }
}
