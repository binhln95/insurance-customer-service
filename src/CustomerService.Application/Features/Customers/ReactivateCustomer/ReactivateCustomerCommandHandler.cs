using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.ReactivateCustomer;

public sealed class ReactivateCustomerCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<ReactivateCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(ReactivateCustomerCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        customer.Reactivate(clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
