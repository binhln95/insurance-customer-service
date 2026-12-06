using CustomerService.Application.Features.Customers.Common;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.UpdateContactDetails;

public sealed class UpdateCustomerContactDetailsCommandValidator : AbstractValidator<UpdateCustomerContactDetailsCommand>
{
    public UpdateCustomerContactDetailsCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Email).EmailRule();
        RuleFor(x => x.PhoneNumber).PhoneRule();
    }
}
