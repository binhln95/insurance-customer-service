using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.UpdateContactDetails;

public sealed class UpdateCustomerContactDetailsCommandHandler(
    IRepository<Customer, CustomerId> customers,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<UpdateCustomerContactDetailsCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(UpdateCustomerContactDetailsCommand request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetRequiredAsync(request.CustomerId, cancellationToken);

        var email = Email.Create(request.Email);
        if (email != customer.Email)
        {
            await customers.EnsureEmailAvailableAsync(email, customer.Id, cancellationToken);
        }

        customer.ChangeContactDetails(
            email,
            string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : PhoneNumber.Create(request.PhoneNumber),
            clock.UtcNow);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return CustomerDto.From(customer);
    }
}
