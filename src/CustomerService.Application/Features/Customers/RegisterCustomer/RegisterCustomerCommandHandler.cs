using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.RegisterCustomer;

public sealed class RegisterCustomerCommandHandler(
    IRepository<Customer, CustomerId> customers,
    ITenantContext tenant,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<RegisterCustomerCommand, CustomerDto>
{
    public async Task<CustomerDto> Handle(RegisterCustomerCommand request, CancellationToken cancellationToken)
    {
        var tenantId = tenant.RequireTenantId();
        var email = Email.Create(request.Email);
        await customers.EnsureEmailAvailableAsync(email, exceptCustomerId: null, cancellationToken);

        var customer = Customer.Register(
            tenantId,
            PersonName.Create(request.FirstName, request.MiddleName, request.LastName),
            request.DateOfBirth,
            request.Gender,
            email,
            string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : PhoneNumber.Create(request.PhoneNumber),
            clock.UtcNow);

        if (request.Address is { } address)
        {
            customer.AddAddress(address.Type, address.ToPostalAddress(), makePrimary: true, clock.UtcNow);
        }

        customers.Add(customer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return CustomerDto.From(customer);
    }
}
