using CustomerService.Application.Features.Customers.Addresses;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Contacts;
using CustomerService.Application.Features.Customers.Identifications;
using CustomerService.Application.Features.Customers.Lifecycle;
using CustomerService.Application.Features.Customers.Profile;
using CustomerService.Application.Features.Customers.Registration;
using CustomerService.Domain.Customers;

namespace CustomerService.Api.GraphQL.Types;

// GraphQL input types. Resolvers map them onto Application commands, so the public schema
// can evolve separately from the use-case signatures.

/// <summary>A natural person. Contacts, addresses and identifications are optional at registration; the first address is primary.</summary>
public sealed record RegisterIndividualCustomerInput(
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string? Nationality,
    IReadOnlyList<ContactInput>? Contacts,
    IReadOnlyList<AddressInput>? Addresses,
    IReadOnlyList<IdentificationInput>? Identifications,
    bool Activate = false,
    bool AcknowledgePotentialDuplicates = false)
{
    public RegisterIndividualCustomerCommand ToCommand() =>
        new(FirstName, MiddleName, LastName, DateOfBirth, Gender, Nationality, Contacts, Addresses, Identifications, Activate, AcknowledgePotentialDuplicates);
}

/// <summary>A legal entity. To activate it, it needs an address of type REGISTERED.</summary>
public sealed record RegisterCorporateCustomerInput(
    string LegalName,
    string? TradingName,
    string RegistrationNumber,
    string RegistrationCountry,
    string? TaxIdentificationNumber,
    DateOnly? IncorporationDate,
    IReadOnlyList<ContactInput>? Contacts,
    IReadOnlyList<AddressInput>? Addresses,
    IReadOnlyList<IdentificationInput>? Identifications,
    bool Activate = false,
    bool AcknowledgePotentialDuplicates = false)
{
    public RegisterCorporateCustomerCommand ToCommand() =>
        new(LegalName, TradingName, RegistrationNumber, RegistrationCountry, TaxIdentificationNumber, IncorporationDate,
            Contacts, Addresses, Identifications, Activate, AcknowledgePotentialDuplicates);
}

public sealed record UpdateIndividualProfileInput(
    Guid CustomerId,
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string? Nationality,
    string? Reason)
{
    public UpdateIndividualProfileCommand ToCommand() =>
        new(CustomerId, FirstName, MiddleName, LastName, DateOfBirth, Gender, Nationality, Reason);
}

public sealed record UpdateCorporateProfileInput(
    Guid CustomerId,
    string LegalName,
    string? TradingName,
    string RegistrationNumber,
    string RegistrationCountry,
    string? TaxIdentificationNumber,
    DateOnly? IncorporationDate,
    string? Reason)
{
    public UpdateCorporateProfileCommand ToCommand() =>
        new(CustomerId, LegalName, TradingName, RegistrationNumber, RegistrationCountry, TaxIdentificationNumber, IncorporationDate, Reason);
}

public sealed record ActivateCustomerInput(Guid CustomerId)
{
    public ActivateCustomerCommand ToCommand() => new(CustomerId);
}

public sealed record DeactivateCustomerInput(Guid CustomerId, string Reason)
{
    public DeactivateCustomerCommand ToCommand() => new(CustomerId, Reason);
}

public sealed record ReactivateCustomerInput(Guid CustomerId, string Reason)
{
    public ReactivateCustomerCommand ToCommand() => new(CustomerId, Reason);
}

public sealed record AddCustomerContactInput(Guid CustomerId, ContactInput Contact, bool MakePrimary = false)
{
    public AddCustomerContactCommand ToCommand() => new(CustomerId, Contact, MakePrimary);
}

public sealed record UpdateCustomerContactInput(Guid CustomerId, Guid ContactId, string Value)
{
    public UpdateCustomerContactCommand ToCommand() => new(CustomerId, ContactId, Value);
}

public sealed record CustomerContactRefInput(Guid CustomerId, Guid ContactId)
{
    public RemoveCustomerContactCommand ToRemoveCommand() => new(CustomerId, ContactId);

    public SetPrimaryCustomerContactCommand ToSetPrimaryCommand() => new(CustomerId, ContactId);
}

public sealed record AddCustomerAddressInput(Guid CustomerId, AddressInput Address, bool MakePrimary = false)
{
    public AddCustomerAddressCommand ToCommand() => new(CustomerId, Address, MakePrimary);
}

public sealed record UpdateCustomerAddressInput(Guid CustomerId, Guid AddressId, AddressInput Address)
{
    public UpdateCustomerAddressCommand ToCommand() => new(CustomerId, AddressId, Address);
}

public sealed record CustomerAddressRefInput(Guid CustomerId, Guid AddressId)
{
    public RemoveCustomerAddressCommand ToRemoveCommand() => new(CustomerId, AddressId);

    public SetPrimaryCustomerAddressCommand ToSetPrimaryCommand() => new(CustomerId, AddressId);
}

public sealed record AddCustomerIdentificationInput(Guid CustomerId, IdentificationInput Identification)
{
    public AddCustomerIdentificationCommand ToCommand() => new(CustomerId, Identification);
}

public sealed record UpdateCustomerIdentificationInput(
    Guid CustomerId,
    Guid IdentificationId,
    string Number,
    string IssuingCountry,
    DateOnly? ExpiryDate,
    string Reason)
{
    public UpdateCustomerIdentificationCommand ToCommand() => new(CustomerId, IdentificationId, Number, IssuingCountry, ExpiryDate, Reason);
}

public sealed record RemoveCustomerIdentificationInput(Guid CustomerId, Guid IdentificationId, string Reason)
{
    public RemoveCustomerIdentificationCommand ToCommand() => new(CustomerId, IdentificationId, Reason);
}
