using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.SearchCustomers;

public sealed class SearchCustomersQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<SearchCustomersQuery, PagedResult<CustomerDto>>
{
    public async Task<PagedResult<CustomerDto>> Handle(SearchCustomersQuery request, CancellationToken cancellationToken)
    {
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : Email.Create(request.Email);
        var spec = new CustomerSearchSpec(request.Name, email, request.Status, request.Page, request.PageSize);

        var total = await customers.CountAsync(spec, cancellationToken);
        var page = await customers.ListAsync(spec, cancellationToken);

        return new PagedResult<CustomerDto>(page.Select(CustomerDto.From).ToList(), request.Page, request.PageSize, total);
    }
}
