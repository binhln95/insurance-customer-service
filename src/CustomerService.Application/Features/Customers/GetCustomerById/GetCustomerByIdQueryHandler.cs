using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.GetCustomerById;

public sealed class GetCustomerByIdQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<GetCustomerByIdQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByIdAsync(new CustomerId(request.CustomerId), cancellationToken);
        return customer is null ? null : CustomerDto.From(customer);
    }
}
