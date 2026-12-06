using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.RemoveAddress;

public sealed class RemoveCustomerAddressCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<RemoveCustomerAddressCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(RemoveCustomerAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        customer.RemoveAddress(new AddressId(request.AddressId), clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
