using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.AddAddress;

/// <summary>Adds an address. The customer's first address always becomes primary.</summary>
public sealed record AddCustomerAddressCommand(Guid CustomerId, AddressInput Address, bool MakePrimary)
    : ICommand<CustomerDto>;
