using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.RemoveAddress;

/// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
public sealed record RemoveCustomerAddressCommand(Guid CustomerId, Guid AddressId) : ICommand<CustomerDto>;
