using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.SearchCustomers;

/// <summary>Pages through the caller's tenant's customers. Every filter is optional.</summary>
/// <param name="Name">Matches any part of the first, middle or last name, case-insensitively.</param>
/// <param name="Email">Exact email match (case-insensitive).</param>
public sealed record SearchCustomersQuery(
    string? Name,
    string? Email,
    CustomerStatus? Status,
    int Page = 1,
    int PageSize = SearchCustomersQuery.DefaultPageSize)
    : IQuery<PagedResult<CustomerDto>>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}
