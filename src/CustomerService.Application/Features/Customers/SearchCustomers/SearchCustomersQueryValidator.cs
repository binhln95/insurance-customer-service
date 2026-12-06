using FluentValidation;

namespace CustomerService.Application.Features.Customers.SearchCustomers;

public sealed class SearchCustomersQueryValidator : AbstractValidator<SearchCustomersQuery>
{
    public SearchCustomersQueryValidator()
    {
        RuleFor(x => x.Name).MaximumLength(100);
        RuleFor(x => x.Email).MaximumLength(Domain.Customers.Email.MaxLength).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, SearchCustomersQuery.MaxPageSize);
    }
}
