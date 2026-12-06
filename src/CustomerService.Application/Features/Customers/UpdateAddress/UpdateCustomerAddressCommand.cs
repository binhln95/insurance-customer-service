using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.UpdateAddress;

public sealed record UpdateCustomerAddressCommand(Guid CustomerId, Guid AddressId, AddressInput Address)
    : ICommand<CustomerDto>;
