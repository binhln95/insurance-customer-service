using CustomerService.Application.Features.Customers.Common;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.UpdatePersonalDetails;

public sealed class UpdateCustomerPersonalDetailsCommandValidator : AbstractValidator<UpdateCustomerPersonalDetailsCommand>
{
    public UpdateCustomerPersonalDetailsCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.FirstName).RequiredNamePart();
        RuleFor(x => x.MiddleName).MaximumLength(Domain.Customers.PersonName.PartMaxLength);
        RuleFor(x => x.LastName).RequiredNamePart();
        RuleFor(x => x.DateOfBirth).DateOfBirthRule();
        RuleFor(x => x.Gender).IsInEnum();
    }
}
