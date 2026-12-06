using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Specifications;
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

    /// <summary>Fails if another customer of the current tenant already uses <paramref name="email"/>.</summary>
    public static async Task EnsureEmailAvailableAsync(
        this IReadRepository<Customer, CustomerId> customers,
        Email email,
        CustomerId? exceptCustomerId,
        CancellationToken cancellationToken)
    {
        if (await customers.AnyAsync(new CustomerByEmailSpec(email, exceptCustomerId), cancellationToken))
        {
            throw new ConflictException(CustomerErrorCodes.EmailTaken, "Another customer already uses this email address.");
        }
    }
}

public static class CustomerErrorCodes
{
    public const string EmailTaken = "customer.email_taken";
}
