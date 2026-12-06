using CustomerService.Api.Auth;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.GetCustomerById;
using HotChocolate.ApolloFederation.Types;
using MediatR;

namespace CustomerService.Api.GraphQL.Types;

/// <summary>
/// GraphQL <c>Customer</c>. A federation entity keyed by <c>id</c>, so other subgraphs (Application, Policy...)
/// can return a <c>Customer</c> by id and the gateway fetches its fields from here.
/// Every field requires <c>customer:read</c>, including when resolved through the gateway's <c>_entities</c>.
/// </summary>
public sealed class CustomerObjectType : ObjectType<CustomerDto>
{
    protected override void Configure(IObjectTypeDescriptor<CustomerDto> descriptor)
    {
        descriptor.Name("Customer");
        descriptor.Authorize(Permissions.CustomerRead);

        descriptor.Key("id").ResolveReferenceWith(_ => ResolveReferenceAsync(default, default!, default));

        descriptor.Field(c => c.TenantId).Description("Owning tenant, from the Identity service.");
        descriptor.Field(c => c.FullName).Description("First, middle and last name joined with spaces.");
        descriptor.Field(c => c.Addresses).Description("The primary address comes first.");
    }

    /// <summary>Resolves a <c>Customer</c> referenced by another subgraph. Tenant-scoped like every other read.</summary>
    private static Task<CustomerDto?> ResolveReferenceAsync(Guid id, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerByIdQuery(id), cancellationToken);
}

public sealed class AddressObjectType : ObjectType<AddressDto>
{
    protected override void Configure(IObjectTypeDescriptor<AddressDto> descriptor)
    {
        descriptor.Name("Address");
        descriptor.Field(a => a.CountryCode).Description("ISO 3166-1 alpha-2 country code, e.g. SG.");
        descriptor.Field(a => a.Region).Description("State, province or region, where the country uses one.");
    }
}

public sealed class CustomerPageObjectType : ObjectType<PagedResult<CustomerDto>>
{
    protected override void Configure(IObjectTypeDescriptor<PagedResult<CustomerDto>> descriptor)
    {
        descriptor.Name("CustomerPage");
        descriptor.Ignore(p => p.Map<object>(default!));
        descriptor.Field(p => p.Page).Description("1-based page number.");
    }
}
