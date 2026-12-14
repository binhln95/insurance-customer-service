using CustomerService.Api.Auth;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Models;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Queries;
using HotChocolate.ApolloFederation.Types;
using MediatR;

namespace CustomerService.Api.GraphQL.Types;

/// <summary>
/// GraphQL <c>Customer</c>. A federation entity keyed by <c>id</c>, so other subgraphs (Policy, Claims...)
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
        descriptor.Field(c => c.CustomerNumber).Description("Human-readable reference, unique in the tenant, e.g. CUS-00000042.");
        descriptor.Field(c => c.DisplayName).Description("Full name of an individual, legal name of a corporate customer.");
        descriptor.Field(c => c.Individual).Description("Set for INDIVIDUAL customers, null for CORPORATE.");
        descriptor.Field(c => c.Corporate).Description("Set for CORPORATE customers, null for INDIVIDUAL.");
        descriptor.Field(c => c.Contacts).Description("Emails first, then phones; the primary of each type first.");
        descriptor.Field(c => c.Addresses).Description("The primary address comes first.");
        descriptor.Field(c => c.Status).Description("Only ACTIVE customers may be used by processes that require an active customer.");

        descriptor.Field<CustomerResolvers>(r => r.GetAuditTrailAsync(default!, default!, default, default, default))
            .Name("auditTrail")
            .Description("Who changed what, when and why, newest first. Requires audit:read.")
            .Authorize(Permissions.AuditRead);
    }

    /// <summary>Resolves a <c>Customer</c> referenced by another subgraph. Tenant-scoped like every other read.</summary>
    private static Task<CustomerDto?> ResolveReferenceAsync(Guid id, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new GetCustomerByIdQuery(id), cancellationToken);
}

public sealed class CustomerResolvers
{
    public Task<PagedResult<AuditRecordDto>> GetAuditTrailAsync(
        [Parent] CustomerDto customer,
        [Service] ISender sender,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = GetCustomerAuditTrailQuery.DefaultPageSize) =>
        sender.Send(new GetCustomerAuditTrailQuery(customer.Id, page, pageSize), cancellationToken);
}

public sealed class IndividualProfileObjectType : ObjectType<IndividualProfileDto>
{
    protected override void Configure(IObjectTypeDescriptor<IndividualProfileDto> descriptor)
    {
        descriptor.Name("IndividualProfile");
        descriptor.Field(p => p.FullName).Description("First, middle and last name joined with spaces.");
        descriptor.Field(p => p.Nationality).Description("ISO 3166-1 alpha-2 country code, e.g. SG.");
    }
}

public sealed class CorporateProfileObjectType : ObjectType<CorporateProfileDto>
{
    protected override void Configure(IObjectTypeDescriptor<CorporateProfileDto> descriptor)
    {
        descriptor.Name("CorporateProfile");
        descriptor.Field(p => p.RegistrationNumber).Description("Business registration number, upper-case without spaces or dashes.");
        descriptor.Field(p => p.RegistrationCountry).Description("ISO 3166-1 alpha-2 country code, e.g. SG.");
    }
}

public sealed class ContactObjectType : ObjectType<ContactDto>
{
    protected override void Configure(IObjectTypeDescriptor<ContactDto> descriptor)
    {
        descriptor.Name("Contact");
        descriptor.Field(c => c.Value).Description("Lower-case email, or phone number in E.164 form (+6561234567).");
        descriptor.Field(c => c.IsPrimary).Description("At most one contact of each type is primary.");
    }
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

/// <summary>
/// An identity document. <c>maskedNumber</c> is for everyone who can read the customer; the full
/// <c>number</c> requires <c>customer:read_sensitive</c> (least privilege): selecting it without the
/// permission returns an authorization error for that field.
/// </summary>
public sealed class IdentificationObjectType : ObjectType<IdentificationDto>
{
    protected override void Configure(IObjectTypeDescriptor<IdentificationDto> descriptor)
    {
        descriptor.Name("Identification");
        descriptor.Field(i => i.Number)
            .Description("Full number. Requires customer:read_sensitive.")
            .Authorize(Permissions.CustomerReadSensitive);
        descriptor.Field(i => i.MaskedNumber).Description("The number with all but the last four characters hidden.");
        descriptor.Field(i => i.IssuingCountry).Description("ISO 3166-1 alpha-2 country code, e.g. SG.");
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

public sealed class AuditRecordObjectType : ObjectType<AuditRecordDto>
{
    protected override void Configure(IObjectTypeDescriptor<AuditRecordDto> descriptor)
    {
        descriptor.Name("AuditRecord");
        descriptor.Field(a => a.Action).Description("The event type, e.g. CustomerDeactivated.");
        descriptor.Field(a => a.ActorId).Description("Identity user id of whoever made the change.");
        descriptor.Field(a => a.ChangedFields).Description("Names of the changed fields (values are not recorded).");
        descriptor.Field(a => a.Details).Description("The event's data as JSON: ids, types, change kind.");
    }
}

public sealed class AuditRecordPageObjectType : ObjectType<PagedResult<AuditRecordDto>>
{
    protected override void Configure(IObjectTypeDescriptor<PagedResult<AuditRecordDto>> descriptor)
    {
        descriptor.Name("AuditRecordPage");
        descriptor.Ignore(p => p.Map<object>(default!));
    }
}

public sealed class DuplicateMatchObjectType : ObjectType<DuplicateMatch>
{
    protected override void Configure(IObjectTypeDescriptor<DuplicateMatch> descriptor)
    {
        descriptor.Name("DuplicateMatch");
        descriptor.Field(m => m.IsDefinite)
            .Description("Same identification or registration number: the registration cannot go ahead.");
    }
}
