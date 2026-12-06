using CustomerService.Application.Common.Messaging;
using CustomerService.Application.Features.Customers.Common;

namespace CustomerService.Application.Features.Customers.UpdateContactDetails;

/// <summary>Replaces email and phone. A <c>null</c> phone number removes it.</summary>
public sealed record UpdateCustomerContactDetailsCommand(Guid CustomerId, string Email, string? PhoneNumber)
    : ICommand<CustomerDto>;
