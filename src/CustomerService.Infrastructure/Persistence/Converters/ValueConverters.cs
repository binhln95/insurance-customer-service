using CustomerService.Domain.Customers;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace CustomerService.Infrastructure.Persistence.Converters;

// Strongly-typed ids <-> uuid
internal sealed class CustomerIdConverter() : ValueConverter<CustomerId, Guid>(id => id.Value, value => new CustomerId(value));

internal sealed class AddressIdConverter() : ValueConverter<AddressId, Guid>(id => id.Value, value => new AddressId(value));

// Value objects <-> text
internal sealed class EmailConverter() : ValueConverter<Email, string>(email => email.Value, value => Email.Create(value));

internal sealed class PhoneNumberConverter() : ValueConverter<PhoneNumber, string>(phone => phone.Value, value => PhoneNumber.Create(value));

/// <summary>
/// Stores enums as snake_case text (e.g. <c>NotSpecified</c> -> <c>not_specified</c>) guarded by a CHECK constraint,
/// instead of Postgres ENUM types, so adding a member is a simple migration.
/// </summary>
internal sealed class SnakeCaseEnumConverter<TEnum>() : ValueConverter<TEnum, string>(
    value => EnumNaming.ToSnakeCase(value.ToString()),
    value => Enum.Parse<TEnum>(value.Replace("_", string.Empty), true))
    where TEnum : struct, Enum;

internal static class EnumNaming
{
    public static string ToSnakeCase(string name) =>
        string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + char.ToLowerInvariant(c) : char.ToLowerInvariant(c).ToString()));
}

internal static class EnumCheck
{
    /// <summary>SQL for <c>column IN ('a','b',...)</c> built from the enum's members.</summary>
    public static string In<TEnum>(string column)
        where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{EnumNaming.ToSnakeCase(n)}'"))})";
}
