using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.SetPrimaryAddress;

public sealed record SetPrimaryCustomerAddressCommand(Guid CustomerId, Guid AddressId) : ICommand<CustomerDto>;
