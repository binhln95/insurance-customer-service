using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.DeactivateCustomer;

/// <summary>Deactivates a customer. The record is kept (policies and claims refer to it) but can no longer be changed.</summary>
public sealed record DeactivateCustomerCommand(Guid CustomerId, string Reason) : ICommand<CustomerDto>;
