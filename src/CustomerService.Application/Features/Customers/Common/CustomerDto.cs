using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

public sealed record CustomerDto(
    Guid Id,
    Guid TenantId,
    string FirstName,
    string? MiddleName,
    string LastName,
    string FullName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Email,
    string? PhoneNumber,
    CustomerStatus Status,
    DateTime? DeactivatedAt,
    string? DeactivationReason,
    IReadOnlyList<AddressDto> Addresses)
{
    public static CustomerDto From(Customer customer) =>
        new(
            customer.Id.Value,
            customer.TenantId,
            customer.Name.FirstName,
            customer.Name.MiddleName,
            customer.Name.LastName,
            customer.Name.FullName,
            customer.DateOfBirth,
            customer.Gender,
            customer.Email.Value,
            customer.PhoneNumber?.Value,
            customer.Status,
            customer.DeactivatedAt,
            customer.DeactivationReason,
            customer.Addresses
                .OrderByDescending(a => a.IsPrimary)
                .Select(AddressDto.From)
                .ToList());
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
