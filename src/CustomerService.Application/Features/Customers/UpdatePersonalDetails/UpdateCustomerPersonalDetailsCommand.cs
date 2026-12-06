using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.UpdatePersonalDetails;

public sealed record UpdateCustomerPersonalDetailsCommand(
    Guid CustomerId,
    string FirstName,
    string? MiddleName,
    string LastName,
    DateOnly DateOfBirth,
    Gender Gender)
    : ICommand<CustomerDto>;
