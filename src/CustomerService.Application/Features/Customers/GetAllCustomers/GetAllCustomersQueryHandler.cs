using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.GetAllCustomers;

public sealed class GetAllCustomersQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<GetAllCustomersQuery, IReadOnlyList<CustomerDto>>
{
    public async Task<IReadOnlyList<CustomerDto>> Handle(GetAllCustomersQuery request, CancellationToken cancellationToken)
    {
        var all = await customers.ListAsync(new AllCustomersSpec(request.Status), cancellationToken);
        return all.Select(CustomerDto.From).ToList();
    }
}
