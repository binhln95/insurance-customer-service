using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.DeactivateCustomer;

public sealed class DeactivateCustomerCommandValidator : AbstractValidator<DeactivateCustomerCommand>
{
    public DeactivateCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(Customer.DeactivationReasonMaxLength);
    }
}
