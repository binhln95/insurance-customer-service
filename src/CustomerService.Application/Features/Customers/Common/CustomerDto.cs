using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

/// <summary>A customer as returned to callers. Exactly one of <see cref="Individual"/> and <see cref="Corporate"/> is set, matching <see cref="Type"/>.</summary>
public sealed record CustomerDto(
    Guid Id,
    Guid TenantId,
    string CustomerNumber,
    CustomerType Type,
    CustomerStatus Status,
    string DisplayName,
    IndividualProfileDto? Individual,
    CorporateProfileDto? Corporate,
    string? PrimaryEmail,
    string? PrimaryPhone,
    IReadOnlyList<ContactDto> Contacts,
    IReadOnlyList<AddressDto> Addresses,
    IReadOnlyList<IdentificationDto> Identifications,
    DateTime? ActivatedAt,
    DateTime? DeactivatedAt,
    string? DeactivationReason)
{
    public static CustomerDto From(Customer customer) =>
        new(
            customer.Id.Value,
            customer.TenantId,
            customer.Number.Value,
            customer.Type,
            customer.Status,
            customer.DisplayName,
            customer.Individual is { } individual ? IndividualProfileDto.From(individual) : null,
            customer.Corporate is { } corporate ? CorporateProfileDto.From(corporate) : null,
            customer.PrimaryContact(ContactType.Email)?.Value,
            customer.PrimaryContact(ContactType.Phone)?.Value,
            customer.Contacts
                .OrderBy(c => c.Type)
                .ThenByDescending(c => c.IsPrimary)
                .Select(ContactDto.From)
                .ToList(),
            customer.Addresses
                .OrderByDescending(a => a.IsPrimary)
                .Select(AddressDto.From)
                .ToList(),
            customer.Identifications.Select(IdentificationDto.From).ToList(),
            customer.ActivatedAt,
            customer.DeactivatedAt,
            customer.DeactivationReason);
}

public sealed record IndividualProfileDto(
    string FirstName,
    string? MiddleName,
    string LastName,
    string FullName,
    DateOnly DateOfBirth,
    Gender Gender,
    string? Nationality)
{
    public static IndividualProfileDto From(IndividualProfile profile) =>
        new(
            profile.Name.FirstName,
            profile.Name.MiddleName,
            profile.Name.LastName,
            profile.Name.FullName,
            profile.DateOfBirth,
            profile.Gender,
            profile.Nationality);
}

public sealed record CorporateProfileDto(
    string LegalName,
    string? TradingName,
    string RegistrationNumber,
    string RegistrationCountry,
    string? TaxIdentificationNumber,
    DateOnly? IncorporationDate)
{
    public static CorporateProfileDto From(CorporateProfile profile) =>
        new(
            profile.LegalName,
            profile.TradingName,
            profile.RegistrationNumber,
            profile.RegistrationCountry,
            profile.TaxIdentificationNumber,
            profile.IncorporationDate);
}

public sealed record ContactDto(Guid Id, ContactType Type, string Value, bool IsPrimary)
{
    public static ContactDto From(CustomerContact contact) => new(contact.Id.Value, contact.Type, contact.Value, contact.IsPrimary);
}

public sealed record AddressDto(
    Guid Id,
    AddressType Type,
    string Line1,
    string? Line2,
    string City,
    string? Region,
    string? PostalCode,
    string CountryCode,
    bool IsPrimary)
{
    public static AddressDto From(CustomerAddress address) =>
        new(
            address.Id.Value,
            address.Type,
            address.Address.Line1,
            address.Address.Line2,
            address.Address.City,
            address.Address.Region,
            address.Address.PostalCode,
            address.Address.CountryCode,
            address.IsPrimary);
}

/// <summary>
/// An identification record. <see cref="Number"/> is the full number: the API only exposes it to callers with
/// the <c>customer:read_sensitive</c> permission; everyone else gets <see cref="MaskedNumber"/>.
/// </summary>
public sealed record IdentificationDto(
    Guid Id,
    IdentificationType Type,
    string Number,
    string MaskedNumber,
    string IssuingCountry,
    DateOnly? ExpiryDate)
{
    public static IdentificationDto From(CustomerIdentification identification) =>
        new(
            identification.Id.Value,
            identification.Type,
            identification.Number,
            identification.MaskedNumber,
            identification.IssuingCountry,
            identification.ExpiryDate);
}
