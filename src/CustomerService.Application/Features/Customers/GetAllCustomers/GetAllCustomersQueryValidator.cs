using FluentValidation;

namespace CustomerService.Application.Features.Customers.GetAllCustomers;

public sealed class GetAllCustomersQueryValidator : AbstractValidator<GetAllCustomersQuery>
{
    public GetAllCustomersQueryValidator() => RuleFor(x => x.Status).IsInEnum();
}
