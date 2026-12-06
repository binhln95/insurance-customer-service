using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.RegisterCustomer;

/// <summary>Registers a customer in the caller's tenant, optionally with a first (primary) address.</summary>
public sealed record RegisterCustomerCommand(
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender,
    string Email,
    string? PhoneNumber,
    AddressInput? Address)
    : ICommand<CustomerDto>;
