using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Common;

internal static class CustomerRepositoryExtensions
{
    public static async Task<Customer> GetRequiredAsync(
        this IReadRepository<Customer, CustomerId> customers,
        Guid customerId,
        CancellationToken cancellationToken) =>
        await customers.GetByIdAsync(new CustomerId(customerId), cancellationToken)
        ?? throw new NotFoundException(nameof(Customer), customerId);
}

/// <summary>Stable <c>reason</c> codes of conflict errors.</summary>
public static class CustomerErrorCodes
{
    public const string IdentificationTaken = "customer.identification_taken";
    public const string RegistrationNumberTaken = "customer.registration_number_taken";
    public const string NumberTaken = "customer.number_taken";
}
