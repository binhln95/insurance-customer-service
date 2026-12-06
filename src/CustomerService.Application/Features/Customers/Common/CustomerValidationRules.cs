using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Common;

/// <summary>
/// Input rules shared by the customer validators. They reject malformed requests early, with every error at once;
/// the domain still enforces its own invariants (e.g. phone format, date of birth range).
/// </summary>
internal static class CustomerValidationRules
{
    public static IRuleBuilderOptions<T, Guid> IdRule<T>(this IRuleBuilder<T, Guid> rule) =>
        rule.NotEmpty();

    public static IRuleBuilderOptions<T, string> RequiredNamePart<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(PersonName.PartMaxLength);

    public static IRuleBuilderOptions<T, string> EmailRule<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Email.MaxLength).EmailAddress();

    // Lenient on length: separators such as spaces and dashes are removed before the E.164 check.
    public static IRuleBuilderOptions<T, string?> PhoneRule<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(32);

    public static IRuleBuilderOptions<T, DateOnly> DateOfBirthRule<T>(this IRuleBuilder<T, DateOnly> rule) =>
        rule.NotEmpty();

    public static IRuleBuilderOptions<T, AddressInput> AddressRule<T>(this IRuleBuilder<T, AddressInput> rule) =>
        rule.NotNull().SetValidator(new AddressInputValidator());
}

internal sealed class AddressInputValidator : AbstractValidator<AddressInput>
{
    public AddressInputValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Line1).NotEmpty().MaximumLength(PostalAddress.LineMaxLength);
        RuleFor(x => x.Line2).MaximumLength(PostalAddress.LineMaxLength);
        RuleFor(x => x.City).NotEmpty().MaximumLength(PostalAddress.CityMaxLength);
        RuleFor(x => x.Region).MaximumLength(PostalAddress.RegionMaxLength);
        RuleFor(x => x.PostalCode).MaximumLength(PostalAddress.PostalCodeMaxLength);
        RuleFor(x => x.CountryCode).NotEmpty().Length(2);
    }
}
