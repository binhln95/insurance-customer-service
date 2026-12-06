using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Api.GraphQL.Types;

// GraphQL input types. Resolvers map them onto Application commands, so the public schema
// can evolve separately from the use-case signatures.

public sealed record RegisterCustomerInput(
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Email,
    string? PhoneNumber,
    AddressInput? Address);

public sealed record UpdateCustomerPersonalDetailsInput(
    Guid CustomerId,
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender);

public sealed record UpdateCustomerContactDetailsInput(Guid CustomerId, string Email, string? PhoneNumber);

public sealed record AddCustomerAddressInput(Guid CustomerId, AddressInput Address, bool MakePrimary = false);

public sealed record UpdateCustomerAddressInput(Guid CustomerId, Guid AddressId, AddressInput Address);

public sealed record RemoveCustomerAddressInput(Guid CustomerId, Guid AddressId);

public sealed record SetPrimaryCustomerAddressInput(Guid CustomerId, Guid AddressId);

public sealed record DeactivateCustomerInput(Guid CustomerId, string Reason);

public sealed record ReactivateCustomerInput(Guid CustomerId);
