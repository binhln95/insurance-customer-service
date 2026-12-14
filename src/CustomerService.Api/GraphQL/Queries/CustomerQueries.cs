using CustomerService.Api.Auth;
using CustomerService.Api.GraphQL.Types;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Queries;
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

    /// <summary>A customer of the caller's tenant by customer number (e.g. CUS-00000042), or null.</summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<CustomerDto?> CustomerByNumber(string customerNumber, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerByNumberQuery(customerNumber), cancellationToken);

    /// <summary>
    /// Pages through the caller's tenant's customers, sorted by display name. Every filter is optional.
    /// <c>name</c> matches part of the full, legal or trading name; the others match exactly.
    /// <c>identificationNumber</c> requires customer:read_sensitive.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<PagedResult<CustomerDto>> Customers(
        [Service] ISender sender,
        CancellationToken cancellationToken,
        string? customerNumber = null,
        CustomerType? type = null,
        string? name = null,
        string? email = null,
        string? phone = null,
        string? identificationNumber = null,
        CustomerStatus? status = null,
        int page = 1,
        int pageSize = SearchCustomersQuery.DefaultPageSize) =>
        sender.Send(
            new SearchCustomersQuery(customerNumber, type, name, email, phone, identificationNumber, status, page, pageSize),
            cancellationToken);

    /// <summary>
    /// Every customer of the caller's tenant with full details, sorted by display name.
    /// Not paged: for large tenants use <c>customers</c> instead.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerRead)]
    public Task<IReadOnlyList<CustomerDto>> AllCustomers(
        [Service] ISender sender,
        CancellationToken cancellationToken,
        CustomerStatus? status = null) =>
        sender.Send(new GetAllCustomersQuery(status), cancellationToken);

    /// <summary>
    /// Dry run of duplicate detection: the existing customers a registration would match, without registering.
    /// Pass exactly one of <c>individual</c> and <c>corporate</c>, with the same fields as the registration.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerCreate)]
    public Task<IReadOnlyList<DuplicateMatch>> PotentialDuplicateCustomers(
        [Service] ISender sender,
        CancellationToken cancellationToken,
        RegisterIndividualCustomerInput? individual = null,
        RegisterCorporateCustomerInput? corporate = null) =>
        sender.Send(new FindPotentialDuplicatesQuery(individual?.ToCommand(), corporate?.ToCommand()), cancellationToken);
}
