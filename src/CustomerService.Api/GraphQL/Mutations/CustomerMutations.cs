using CustomerService.Api.Auth;
using CustomerService.Api.GraphQL.Types;
using CustomerService.Application.Features.Customers.Common;
using HotChocolate.Authorization;
using MediatR;

namespace CustomerService.Api.GraphQL;

/// <summary>Customer management. Every mutation returns the customer as it is after the change.</summary>
public sealed partial class Mutation
{
    // ---- Registration ---------------------------------------------------------------------------

    /// <summary>
    /// Registers a natural person in the caller's tenant, in status REGISTERED (or ACTIVE with activate: true).
    /// Fails with DUPLICATE_CUSTOMER if an identification already belongs to another customer, and with
    /// POTENTIAL_DUPLICATE if likely matches exist and acknowledgePotentialDuplicates is not set.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerCreate)]
    public Task<CustomerDto> RegisterIndividualCustomer(RegisterIndividualCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>
    /// Registers a legal entity in the caller's tenant, in status REGISTERED (or ACTIVE with activate: true).
    /// Fails with DUPLICATE_CUSTOMER if the registration number is taken, and with POTENTIAL_DUPLICATE if likely
    /// matches exist and acknowledgePotentialDuplicates is not set.
    /// </summary>
    [Authorize(Policy = Permissions.CustomerCreate)]
    public Task<CustomerDto> RegisterCorporateCustomer(RegisterCorporateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    // ---- Profile --------------------------------------------------------------------------------

    /// <summary>Replaces the profile of an individual customer. Changing the legal name or date of birth requires a reason.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateIndividualProfile(UpdateIndividualProfileInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>Replaces the profile of a corporate customer. Changing the legal name, registration or tax number requires a reason.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCorporateProfile(UpdateCorporateProfileInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    // ---- Lifecycle ------------------------------------------------------------------------------

    /// <summary>REGISTERED → ACTIVE. The customer needs a contact and an address (corporate: a REGISTERED address).</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> ActivateCustomer(ActivateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>→ INACTIVE, with a reason. Not a deletion; existing policies and claims are not changed. The customer becomes read-only.</summary>
    [Authorize(Policy = Permissions.CustomerDeactivate)]
    public Task<CustomerDto> DeactivateCustomer(DeactivateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>INACTIVE → ACTIVE, with a reason.</summary>
    [Authorize(Policy = Permissions.CustomerDeactivate)]
    public Task<CustomerDto> ReactivateCustomer(ReactivateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    // ---- Contacts -------------------------------------------------------------------------------

    /// <summary>Adds an email or phone (at most 10 contacts). The first of each type becomes primary.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> AddCustomerContact(AddCustomerContactInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerContact(UpdateCustomerContactInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>Removes a contact. An active customer keeps at least one.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> RemoveCustomerContact(CustomerContactRefInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToRemoveCommand(), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> SetPrimaryCustomerContact(CustomerContactRefInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToSetPrimaryCommand(), cancellationToken);

    // ---- Addresses ------------------------------------------------------------------------------

    /// <summary>Adds an address (at most 10). The first address always becomes primary.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> AddCustomerAddress(AddCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerAddress(UpdateCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> RemoveCustomerAddress(CustomerAddressRefInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToRemoveCommand(), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> SetPrimaryCustomerAddress(CustomerAddressRefInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToSetPrimaryCommand(), cancellationToken);

    // ---- Identifications ------------------------------------------------------------------------

    /// <summary>Records an identity document. Fails with CONFLICT if it already belongs to another customer.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> AddCustomerIdentification(AddCustomerIdentificationInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>Corrects an identification record. A reason is required.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerIdentification(UpdateCustomerIdentificationInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);

    /// <summary>Removes an identification record. A reason is required.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> RemoveCustomerIdentification(RemoveCustomerIdentificationInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(input.ToCommand(), cancellationToken);
}
