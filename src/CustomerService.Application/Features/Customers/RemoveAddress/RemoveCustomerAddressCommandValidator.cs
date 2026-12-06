using CustomerService.Application.Features.Customers.Common;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.RemoveAddress;

public sealed class RemoveCustomerAddressCommandValidator : AbstractValidator<RemoveCustomerAddressCommand>
{
    public RemoveCustomerAddressCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.AddressId).IdRule();
    }
}
