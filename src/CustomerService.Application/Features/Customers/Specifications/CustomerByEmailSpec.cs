using CustomerService.Application.Common.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Specifications;

/// <summary>Customers with this email, optionally excluding one customer (used when that customer changes its own email).</summary>
public sealed class CustomerByEmailSpec : Specification<Customer>
{
    public CustomerByEmailSpec(Email email, CustomerId? exceptCustomerId = null)
        : base(c => c.Email == email)
    {
        if (exceptCustomerId is { } excluded)
        {
            Where(c => c.Id != excluded);
        }
    }
}
