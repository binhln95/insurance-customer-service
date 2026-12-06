using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.AddAddress;

public sealed class AddCustomerAddressCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<AddCustomerAddressCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(AddCustomerAddressCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        customer.AddAddress(request.Address.Type, request.Address.ToPostalAddress(), request.MakePrimary, clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
