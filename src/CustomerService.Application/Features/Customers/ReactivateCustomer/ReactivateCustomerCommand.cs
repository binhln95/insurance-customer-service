using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.ReactivateCustomer;

public sealed record ReactivateCustomerCommand(Guid CustomerId) : ICommand<CustomerDto>;
