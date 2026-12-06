using CustomerService.Application.Common.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Specifications;

/// <summary>Every customer of the current tenant, optionally of one status, sorted by name. Not paged; read-only.</summary>
public sealed class AllCustomersSpec : Specification<Customer>
{
    public AllCustomersSpec(CustomerStatus? status = null)
    {
        if (status is { } s)
        {
            Where(c => c.Status == s);
        }

        AddOrderBy(c => c.Name.LastName);
        AddOrderBy(c => c.Name.FirstName);
        AddOrderBy(c => c.Id);
        ApplyNoTracking();
    }
}
