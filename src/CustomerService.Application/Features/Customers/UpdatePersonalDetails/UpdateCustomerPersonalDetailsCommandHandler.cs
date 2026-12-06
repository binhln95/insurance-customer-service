using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.UpdatePersonalDetails;

public sealed class UpdateCustomerPersonalDetailsCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpdateCustomerPersonalDetailsCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(UpdateCustomerPersonalDetailsCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        customer.UpdatePersonalDetails(
            PersonName.Create(request.FirstName, request.MiddleName, request.LastName),
            request.DateOfBirth,
            request.Gender,
            clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
