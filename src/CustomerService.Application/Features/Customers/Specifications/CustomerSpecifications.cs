using CustomerService.Application.Common.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Specifications;

// Every query below runs inside the tenant query filter: it only ever sees the caller's tenant.

/// <summary>Every customer, optionally of one status, sorted by display name. Not paged; read-only.</summary>
public sealed class AllCustomersSpec : Specification<Customer>
{
    public AllCustomersSpec(CustomerStatus? status = null)
    {
        if (status is { } s)
        {
            Where(c => c.Status == s);
        }

        AddOrderBy(c => c.DisplayName);
        AddOrderBy(c => c.Id);
        ApplyNoTracking();
    }
}

public sealed class CustomerByNumberSpec : Specification<Customer>
{
    public CustomerByNumberSpec(CustomerNumber number)
        : base(c => c.Number == number) => ApplyNoTracking();
}

/// <summary>Search filters. All optional and combined with AND. Values must already be normalized.</summary>
/// <param name="Name">Part of the display name (full or legal name) or trading name, case-insensitive.</param>
public sealed record CustomerSearchCriteria(
    CustomerNumber? CustomerNumber = null,
    CustomerType? Type = null,
    string? Name = null,
    string? Email = null,
    string? Phone = null,
    string? IdentificationNumber = null,
    CustomerStatus? Status = null);

/// <summary>Filters customers and sorts them by display name. Paged; read-only.</summary>
public sealed class CustomerSearchSpec : Specification<Customer>
{
    public CustomerSearchSpec(CustomerSearchCriteria criteria, int page, int pageSize)
    {
        if (criteria.CustomerNumber is { } number)
        {
            Where(c => c.Number == number);
        }

        if (criteria.Type is { } type)
        {
            Where(c => c.Type == type);
        }

        if (!string.IsNullOrWhiteSpace(criteria.Name))
        {
            var term = criteria.Name.Trim().ToLower();
            Where(c => c.DisplayName.ToLower().Contains(term)
                       || (c.Corporate != null && c.Corporate.TradingName != null && c.Corporate.TradingName.ToLower().Contains(term)));
        }

        if (criteria.Email is { } email)
        {
            Where(c => c.Contacts.Any(x => x.Type == ContactType.Email && x.Value == email));
        }

        if (criteria.Phone is { } phone)
        {
            Where(c => c.Contacts.Any(x => x.Type == ContactType.Phone && x.Value == phone));
        }

        if (criteria.IdentificationNumber is { } idNumber)
        {
            Where(c => c.Identifications.Any(i => i.Number == idNumber));
        }

        if (criteria.Status is { } status)
        {
            Where(c => c.Status == status);
        }

        AddOrderBy(c => c.DisplayName);
        AddOrderBy(c => c.Id); // stable order across pages

        ApplyPaging(page, pageSize);
        ApplyNoTracking();
    }
}

/// <summary>Customers, other than <paramref name="exceptCustomerId"/>, holding this identity document.</summary>
public sealed class CustomerWithIdentificationSpec : Specification<Customer>
{
    public CustomerWithIdentificationSpec(IdentificationType type, string number, string issuingCountry, CustomerId? exceptCustomerId = null)
        : base(c => c.Identifications.Any(i => i.Type == type && i.Number == number && i.IssuingCountry == issuingCountry))
    {
        if (exceptCustomerId is { } excluded)
        {
            Where(c => c.Id != excluded);
        }

        ApplyNoTracking();
    }
}

/// <summary>Corporate customers, other than <paramref name="exceptCustomerId"/>, with this business registration.</summary>
public sealed class CustomerWithRegistrationNumberSpec : Specification<Customer>
{
    public CustomerWithRegistrationNumberSpec(string registrationNumber, string registrationCountry, CustomerId? exceptCustomerId = null)
        : base(c => c.Corporate != null
                    && c.Corporate.RegistrationNumber == registrationNumber
                    && c.Corporate.RegistrationCountry == registrationCountry)
    {
        if (exceptCustomerId is { } excluded)
        {
            Where(c => c.Id != excluded);
        }

        ApplyNoTracking();
    }
}
