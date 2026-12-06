using CustomerService.Api.Auth;
using CustomerService.Api.GraphQL.Types;
using CustomerService.Application.Features.Customers.AddAddress;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.DeactivateCustomer;
using CustomerService.Application.Features.Customers.ReactivateCustomer;
using CustomerService.Application.Features.Customers.RegisterCustomer;
using CustomerService.Application.Features.Customers.RemoveAddress;
using CustomerService.Application.Features.Customers.SetPrimaryAddress;
using CustomerService.Application.Features.Customers.UpdateAddress;
using CustomerService.Application.Features.Customers.UpdateContactDetails;
using CustomerService.Application.Features.Customers.UpdatePersonalDetails;
using HotChocolate.Authorization;
using MediatR;

namespace CustomerService.Api.GraphQL;

/// <summary>Customer management. Every mutation returns the customer as it is after the change.</summary>
public sealed partial class Mutation
{
    /// <summary>Registers a customer in the caller's tenant. The email must not be used by another customer of the tenant.</summary>
    [Authorize(Policy = Permissions.CustomerCreate)]
    public Task<CustomerDto> RegisterCustomer(RegisterCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(
            new RegisterCustomerCommand(
                input.FirstName, input.MiddleName, input.LastName, input.DateOfBirth, input.Gender,
                input.Email, input.PhoneNumber, input.Address),
            cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerPersonalDetails(UpdateCustomerPersonalDetailsInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(
            new UpdateCustomerPersonalDetailsCommand(
                input.CustomerId, input.FirstName, input.MiddleName, input.LastName, input.DateOfBirth, input.Gender),
            cancellationToken);

    /// <summary>Replaces email and phone number. Omit or null the phone number to remove it.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerContactDetails(UpdateCustomerContactDetailsInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new UpdateCustomerContactDetailsCommand(input.CustomerId, input.Email, input.PhoneNumber), cancellationToken);

    /// <summary>Adds an address (at most 10). The first address always becomes primary.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> AddCustomerAddress(AddCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new AddCustomerAddressCommand(input.CustomerId, input.Address, input.MakePrimary), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> UpdateCustomerAddress(UpdateCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new UpdateCustomerAddressCommand(input.CustomerId, input.AddressId, input.Address), cancellationToken);

    /// <summary>Removes an address. If it was primary, the oldest remaining address becomes primary.</summary>
    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> RemoveCustomerAddress(RemoveCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new RemoveCustomerAddressCommand(input.CustomerId, input.AddressId), cancellationToken);

    [Authorize(Policy = Permissions.CustomerUpdate)]
    public Task<CustomerDto> SetPrimaryCustomerAddress(SetPrimaryCustomerAddressInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new SetPrimaryCustomerAddressCommand(input.CustomerId, input.AddressId), cancellationToken);

    /// <summary>Deactivates a customer. The record is kept but cannot be changed until reactivated.</summary>
    [Authorize(Policy = Permissions.CustomerDeactivate)]
    public Task<CustomerDto> DeactivateCustomer(DeactivateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new DeactivateCustomerCommand(input.CustomerId, input.Reason), cancellationToken);

    [Authorize(Policy = Permissions.CustomerDeactivate)]
    public Task<CustomerDto> ReactivateCustomer(ReactivateCustomerInput input, [Service] ISender sender, CancellationToken cancellationToken) =>
        sender.Send(new ReactivateCustomerCommand(input.CustomerId), cancellationToken);
}
