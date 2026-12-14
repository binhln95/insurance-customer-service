using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Common;

/// <summary>
/// Input rules shared by the customer validators. They reject malformed requests early, with every error at once;
/// the domain still enforces its own invariants (phone format, date ranges, lifecycle...).
/// </summary>
internal static class CustomerValidationRules
{
    public const int MaxInputItems = 10;

    public static IRuleBuilderOptions<T, Guid> IdRule<T>(this IRuleBuilder<T, Guid> rule) =>
        rule.NotEmpty();

    public static IRuleBuilderOptions<T, string> RequiredNamePart<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(PersonName.PartMaxLength);

    public static IRuleBuilderOptions<T, string?> CountryCodeRule<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Length(2);

    public static IRuleBuilderOptions<T, string?> ReasonRule<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(Customer.ReasonMaxLength);

    public static IRuleBuilderOptions<T, string> RequiredReasonRule<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().MaximumLength(Customer.ReasonMaxLength);

    public static IRuleBuilderOptions<T, AddressInput> AddressRule<T>(this IRuleBuilder<T, AddressInput> rule) =>
        rule.NotNull().SetValidator(new AddressInputValidator());

    public static IRuleBuilderOptions<T, ContactInput> ContactRule<T>(this IRuleBuilder<T, ContactInput> rule) =>
        rule.NotNull().SetValidator(new ContactInputValidator());

    public static IRuleBuilderOptions<T, IdentificationInput> IdentificationRule<T>(this IRuleBuilder<T, IdentificationInput> rule) =>
        rule.NotNull().SetValidator(new IdentificationInputValidator());

    public static IRuleBuilderOptions<T, IReadOnlyList<TItem>?> AtMost<T, TItem>(this IRuleBuilder<T, IReadOnlyList<TItem>?> rule, int max) =>
        rule.Must(items => items is null || items.Count <= max).WithMessage($"At most {max} items.");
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

internal sealed class ContactInputValidator : AbstractValidator<ContactInput>
{
    public ContactInputValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Value).NotEmpty().MaximumLength(Email.MaxLength);
        RuleFor(x => x.Value).EmailAddress().When(x => x.Type == ContactType.Email);
    }
}

internal sealed class IdentificationInputValidator : AbstractValidator<IdentificationInput>
{
    public IdentificationInputValidator()
    {
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Number).NotEmpty().MaximumLength(CustomerIdentification.NumberMaxLength + 20); // separators are removed
        RuleFor(x => x.IssuingCountry).NotEmpty().Length(2);
    }
}
