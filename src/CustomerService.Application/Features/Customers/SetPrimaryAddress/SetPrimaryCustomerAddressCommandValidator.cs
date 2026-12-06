using CustomerService.Application.Features.Customers.Common;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.SetPrimaryAddress;

public sealed class SetPrimaryCustomerAddressCommandValidator : AbstractValidator<SetPrimaryCustomerAddressCommand>
{
    public SetPrimaryCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.AddressId).IdRule();
    }
}
