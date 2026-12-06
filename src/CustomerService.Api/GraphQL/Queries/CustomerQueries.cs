using CustomerService.Api.Auth;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.GetAllCustomers;
using CustomerService.Application.Features.Customers.GetCustomerById;
using CustomerService.Application.Features.Customers.SearchCustomers;
using CustomerService.Domain.Customers;
using HotChocolate.Authorization;
using MediatR;

namespace CustomerService.Api.GraphQL;

public sealed partial class Query
{
    /// <summary>A customer of the caller's tenant, or null if there is none with this id.</summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<CustomerDto?> Customer(Guid id, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerByIdQuery(id), cancellationToken);

    /// <summary>
    /// Pages through the caller's tenant's customers, sorted by last name then first name.
    /// <c>name</c> matches part of any name; <c>email</c> must match exactly.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<PagedResult<CustomerDto>> Customers(
        [Service] ISender sender,
        CancellationToken cancellationToken,
        string? name = null,
        string? email = null,
        CustomerStatus? status = null,
        int page = 1,
        int pageSize = SearchCustomersQuery.DefaultPageSize) =>
        sender.Send(new SearchCustomersQuery(name, email, status, page, pageSize), cancellationToken);

    /// <summary>
    /// Every customer of the caller's tenant with full details (addresses included), sorted by last name then first name.
    /// Not paged: for large tenants use <c>customers</c> instead.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<IReadOnlyList<CustomerDto>> AllCustomers(
        [Service] ISender sender,
        CancellationToken cancellationToken,
        CustomerStatus? status = null) =>
        sender.Send(new GetAllCustomersQuery(status), cancellationToken);
}
