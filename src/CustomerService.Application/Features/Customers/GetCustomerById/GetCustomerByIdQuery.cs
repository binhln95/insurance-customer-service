using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.GetCustomerById;

/// <summary>Returns the customer, or <c>null</c> if it does not exist in the caller's tenant.</summary>
public sealed record GetCustomerByIdQuery(Guid CustomerId) : IQuery<CustomerDto?>;
