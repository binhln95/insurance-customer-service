using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.SetPrimaryAddress;

public sealed class SetPrimaryCustomerAddressCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<SetPrimaryCustomerAddressCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(SetPrimaryCustomerAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        customer.SetPrimaryAddress(new AddressId(request.AddressId), clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
