using CustomerService.Domain.Customers;

namespace CustomerService.Application.Common.Interfaces;

/// <summary>Issues the next customer number of a tenant. Numbers are unique and increasing; they may have gaps.</summary>
public interface ICustomerNumberGenerator
{
    Task<CustomerNumber> NextAsync(Guid tenantId, CancellationToken cancellationToken = default);
}
