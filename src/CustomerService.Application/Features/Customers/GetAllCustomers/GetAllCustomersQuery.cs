using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.GetAllCustomers;

/// <summary>
/// Every customer of the caller's tenant with full details (addresses included), sorted by last then first name.
/// Not paged: for large tenants prefer <see cref="SearchCustomers.SearchCustomersQuery"/>.
/// </summary>
public sealed record GetAllCustomersQuery(CustomerStatus? Status = null) : IQuery<IReadOnlyList<CustomerDto>>;
