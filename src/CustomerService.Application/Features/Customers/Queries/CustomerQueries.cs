using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Common.Security;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using FluentValidation;

namespace CustomerService.Application.Features.Customers.Queries;

/// <summary>Returns the customer, or <c>null</c> if it does not exist in the caller's tenant.</summary>
public sealed record GetCustomerByIdQuery(Guid CustomerId) : IQuery<CustomerDto?>;

public sealed class GetCustomerByIdQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<GetCustomerByIdQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(GetCustomerByIdQuery request, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByIdAsync(new CustomerId(request.CustomerId), cancellationToken);
        return customer is null ? null : CustomerDto.From(customer);
    }
}

/// <summary>Returns the customer with this customer number (e.g. <c>CUS-00000042</c>), or <c>null</c>.</summary>
public sealed record GetCustomerByNumberQuery(string CustomerNumber) : IQuery<CustomerDto?>;

public sealed class GetCustomerByNumberQueryValidator : AbstractValidator<GetCustomerByNumberQuery>
{
    public GetCustomerByNumberQueryValidator() => RuleFor(x => x.CustomerNumber).NotEmpty().MaximumLength(Domain.Customers.CustomerNumber.MaxLength);
}

public sealed class GetCustomerByNumberQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<GetCustomerByNumberQuery, CustomerDto?>
{
    public async Task<CustomerDto?> Handle(GetCustomerByNumberQuery request, CancellationToken cancellationToken)
    {
        var customer = await customers.FirstOrDefaultAsync(new CustomerByNumberSpec(CustomerNumber.Create(request.CustomerNumber)), cancellationToken);
        return customer is null ? null : CustomerDto.From(customer);
    }
}

/// <summary>
/// Every customer of the caller's tenant with full details, sorted by display name.
/// Not paged: for large tenants prefer <see cref="SearchCustomersQuery"/>.
/// </summary>
public sealed record GetAllCustomersQuery(CustomerStatus? Status = null) : IQuery<IReadOnlyList<CustomerDto>>;

public sealed class GetAllCustomersQueryValidator : AbstractValidator<GetAllCustomersQuery>
{
    public GetAllCustomersQueryValidator() => RuleFor(x => x.Status).IsInEnum();
}

public sealed class GetAllCustomersQueryHandler(IReadRepository<Customer, CustomerId> customers)
    : IQueryHandler<GetAllCustomersQuery, IReadOnlyList<CustomerDto>>
{
    public async Task<IReadOnlyList<CustomerDto>> Handle(GetAllCustomersQuery request, CancellationToken cancellationToken)
    {
        var all = await customers.ListAsync(new AllCustomersSpec(request.Status), cancellationToken);
        return all.Select(CustomerDto.From).ToList();
    }
}

/// <summary>Pages through the caller's tenant's customers. Every filter is optional; they combine with AND.</summary>
/// <param name="Name">Part of the full, legal or trading name, case-insensitive.</param>
/// <param name="Email">Exact email (case-insensitive).</param>
/// <param name="Phone">Exact phone number; separators are ignored.</param>
/// <param name="IdentificationNumber">Exact identification number. Requires <c>customer:read_sensitive</c>.</param>
public sealed record SearchCustomersQuery(
    string? CustomerNumber = null,
    CustomerType? Type = null,
    string? Name = null,
    string? Email = null,
    string? Phone = null,
    string? IdentificationNumber = null,
    CustomerStatus? Status = null,
    int Page = 1,
    int PageSize = SearchCustomersQuery.DefaultPageSize)
    : IQuery<PagedResult<CustomerDto>>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
}

public sealed class SearchCustomersQueryValidator : AbstractValidator<SearchCustomersQuery>
{
    public SearchCustomersQueryValidator()
    {
        RuleFor(x => x.CustomerNumber).MaximumLength(Domain.Customers.CustomerNumber.MaxLength);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Name).MaximumLength(100);
        RuleFor(x => x.Email).MaximumLength(Domain.Customers.Email.MaxLength).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(32);
        RuleFor(x => x.IdentificationNumber).MaximumLength(CustomerIdentification.NumberMaxLength + 20);
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, SearchCustomersQuery.MaxPageSize);
    }
}

public sealed class SearchCustomersQueryHandler(IReadRepository<Customer, CustomerId> customers, ICurrentUser currentUser)
    : IQueryHandler<SearchCustomersQuery, PagedResult<CustomerDto>>
{
    public async Task<PagedResult<CustomerDto>> Handle(SearchCustomersQuery request, CancellationToken cancellationToken)
    {
        var searchesByIdentification = !string.IsNullOrWhiteSpace(request.IdentificationNumber);
        if (searchesByIdentification && !currentUser.HasPermission(CustomerPermissions.ReadSensitive))
        {
            throw new ForbiddenException("AUTH_NOT_AUTHORIZED", $"Searching by identification number requires the {CustomerPermissions.ReadSensitive} permission.");
        }

        var criteria = new CustomerSearchCriteria(
            string.IsNullOrWhiteSpace(request.CustomerNumber) ? null : CustomerNumber.Create(request.CustomerNumber),
            request.Type,
            request.Name,
            string.IsNullOrWhiteSpace(request.Email) ? null : Email.Create(request.Email).Value,
            string.IsNullOrWhiteSpace(request.Phone) ? null : PhoneNumber.Create(request.Phone).Value,
            searchesByIdentification ? CustomerIdentification.NormalizeNumber(request.IdentificationNumber) : null,
            request.Status);
        var spec = new CustomerSearchSpec(criteria, request.Page, request.PageSize);

        var total = await customers.CountAsync(spec, cancellationToken);
        var page = await customers.ListAsync(spec, cancellationToken);

        return new PagedResult<CustomerDto>(page.Select(CustomerDto.From).ToList(), request.Page, request.PageSize, total);
    }
}

/// <summary>The customer's audit trail, newest first.</summary>
public sealed record GetCustomerAuditTrailQuery(Guid CustomerId, int Page = 1, int PageSize = GetCustomerAuditTrailQuery.DefaultPageSize)
    : IQuery<PagedResult<AuditRecordDto>>
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
}

public sealed class GetCustomerAuditTrailQueryValidator : AbstractValidator<GetCustomerAuditTrailQuery>
{
    public GetCustomerAuditTrailQueryValidator()
    {
        RuleFor(x => x.CustomerId).IdRule();
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, GetCustomerAuditTrailQuery.MaxPageSize);
    }
}

public sealed class GetCustomerAuditTrailQueryHandler(IAuditTrail auditTrail)
    : IQueryHandler<GetCustomerAuditTrailQuery, PagedResult<AuditRecordDto>>
{
    public Task<PagedResult<AuditRecordDto>> Handle(GetCustomerAuditTrailQuery request, CancellationToken cancellationToken) =>
        auditTrail.GetForCustomerAsync(new CustomerId(request.CustomerId), request.Page, request.PageSize, cancellationToken);
}
