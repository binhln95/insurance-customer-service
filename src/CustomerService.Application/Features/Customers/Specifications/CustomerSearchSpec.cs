using CustomerService.Application.Common.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Specifications;

/// <summary>
/// Filters customers by name fragment, exact email and status, sorted by last name then first name.
/// Results are read-only (not tracked).
/// </summary>
public sealed class CustomerSearchSpec : Specification<Customer>
{
    public CustomerSearchSpec(string? nameContains, Email? email, CustomerStatus? status, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(nameContains))
        {
            var term = nameContains.Trim().ToLower();
            Where(c => c.Name.FirstName.ToLower().Contains(term)
                       || c.Name.LastName.ToLower().Contains(term)
                       || (c.Name.MiddleName != null && c.Name.MiddleName.ToLower().Contains(term)));
        }

        if (email is not null)
        {
            Where(c => c.Email == email);
        }

        if (status is { } s)
        {
            Where(c => c.Status == s);
        }

        AddOrderBy(c => c.Name.LastName);
        AddOrderBy(c => c.Name.FirstName);
        AddOrderBy(c => c.Id); // stable order across pages

        ApplyPaging(page, pageSize);
        ApplyNoTracking();
    }
}
