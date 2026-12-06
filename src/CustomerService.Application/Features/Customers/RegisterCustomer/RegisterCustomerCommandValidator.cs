using CustomerService.Application.Features.Customers.Common;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.RegisterCustomer;

public sealed class RegisterCustomerCommandValidator : AbstractValidator<RegisterCustomerCommand>
{
    public RegisterCustomerCommandValidator()
    {
        RuleFor(x => x.FirstName).RequiredNamePart();
        RuleFor(x => x.MiddleName).MaximumLength(Domain.Customers.PersonName.PartMaxLength);
        RuleFor(x => x.LastName).RequiredNamePart();
        RuleFor(x => x.DateOfBirth).DateOfBirthRule();
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.Email).EmailRule();
        RuleFor(x => x.PhoneNumber).PhoneRule();
        RuleFor(x => x.Address!).AddressRule().When(x => x.Address is not null);
    }
}
