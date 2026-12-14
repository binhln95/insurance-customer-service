using System.Linq.Expressions;
using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Common.Specifications;
using CustomerService.Domain.Customers;

namespace CustomerService.Application.Features.Customers.Duplicates;

/// <summary>Why an existing customer may be the same party as a new registration.</summary>
public enum DuplicateReason
{
    /// <summary>Definite: the same identity document (type, number, issuing country).</summary>
    SameIdentification,

    /// <summary>Definite: the same business registration number in the same country.</summary>
    SameRegistrationNumber,

    SameTaxIdentificationNumber,
    SameNameAndDateOfBirth,
    SameLegalName,
    SameEmail,
    SamePhone,
}

public sealed record DuplicateMatch(
    Guid CustomerId,
    string CustomerNumber,
    CustomerType Type,
    CustomerStatus Status,
    IReadOnlyList<DuplicateReason> Reasons)
{
    /// <summary>The match is certain: the registration must not go ahead, even if acknowledged.</summary>
    public bool IsDefinite => Reasons.Any(DuplicateCandidate.IsDefinite);
}

/// <summary>
/// The matching data of a customer about to be registered. Values are normalized the same way the domain stores
/// them, so matches are exact (names are compared case-insensitively).
/// </summary>
/// <remarks>
/// Matching rules (P0, exact matches only):
/// individual: identification (definite), first + last name + date of birth, email, phone;
/// corporate: registration number + country (definite), tax number, legal name, email, phone.
/// </remarks>
public sealed record DuplicateCandidate(
    CustomerType Type,
    IndividualProfile? Individual,
    CorporateProfile? Corporate,
    IReadOnlyList<(ContactType Type, string Value)> Contacts,
    IReadOnlyList<(IdentificationType Type, string Number, string IssuingCountry)> Identifications)
{
    public static bool IsDefinite(DuplicateReason reason) =>
        reason is DuplicateReason.SameIdentification or DuplicateReason.SameRegistrationNumber;

    internal IReadOnlyList<string> Emails => Contacts.Where(c => c.Type == ContactType.Email).Select(c => c.Value).ToList();

    internal IReadOnlyList<string> Phones => Contacts.Where(c => c.Type == ContactType.Phone).Select(c => c.Value).ToList();

    internal IReadOnlyList<DuplicateReason> ReasonsToMatch(Customer existing)
    {
        var reasons = new List<DuplicateReason>();

        if (Identifications.Any(n => existing.Identifications.Any(i => i.Type == n.Type && i.Number == n.Number && i.IssuingCountry == n.IssuingCountry)))
        {
            reasons.Add(DuplicateReason.SameIdentification);
        }

        if (Corporate is { } corporate && existing.Corporate is { } other)
        {
            if (other.RegistrationNumber == corporate.RegistrationNumber && other.RegistrationCountry == corporate.RegistrationCountry)
            {
                reasons.Add(DuplicateReason.SameRegistrationNumber);
            }

            if (corporate.TaxIdentificationNumber is { } tin && other.TaxIdentificationNumber == tin)
            {
                reasons.Add(DuplicateReason.SameTaxIdentificationNumber);
            }

            if (string.Equals(other.LegalName, corporate.LegalName, StringComparison.OrdinalIgnoreCase))
            {
                reasons.Add(DuplicateReason.SameLegalName);
            }
        }

        if (Individual is { } individual && existing.Individual is { } person
            && person.DateOfBirth == individual.DateOfBirth
            && string.Equals(person.Name.FirstName, individual.Name.FirstName, StringComparison.OrdinalIgnoreCase)
            && string.Equals(person.Name.LastName, individual.Name.LastName, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add(DuplicateReason.SameNameAndDateOfBirth);
        }

        if (existing.Contacts.Any(c => c.Type == ContactType.Email && Emails.Contains(c.Value)))
        {
            reasons.Add(DuplicateReason.SameEmail);
        }

        if (existing.Contacts.Any(c => c.Type == ContactType.Phone && Phones.Contains(c.Value)))
        {
            reasons.Add(DuplicateReason.SamePhone);
        }

        return reasons;
    }
}

/// <summary>Customers matching any of the candidate's criteria. A coarse database filter; reasons are worked out in memory.</summary>
internal sealed class PotentialDuplicatesSpec : Specification<Customer>
{
    public PotentialDuplicatesSpec(DuplicateCandidate candidate, int take)
    {
        Expression<Func<Customer, bool>>? any = null;
        void Or(Expression<Func<Customer, bool>> criterion) => any = any is null ? criterion : any.OrElse(criterion);

        if (candidate.Individual is { } individual)
        {
            var first = individual.Name.FirstName.ToLower();
            var last = individual.Name.LastName.ToLower();
            var dob = individual.DateOfBirth;
            Or(c => c.Individual != null
                    && c.Individual.DateOfBirth == dob
                    && c.Individual.Name.FirstName.ToLower() == first
                    && c.Individual.Name.LastName.ToLower() == last);
        }

        if (candidate.Corporate is { } corporate)
        {
            var legalName = corporate.LegalName.ToLower();
            var registration = corporate.RegistrationNumber;
            Or(c => c.Corporate != null && (c.Corporate.LegalName.ToLower() == legalName || c.Corporate.RegistrationNumber == registration));

            if (corporate.TaxIdentificationNumber is { } tin)
            {
                Or(c => c.Corporate != null && c.Corporate.TaxIdentificationNumber == tin);
            }
        }

        var emails = candidate.Emails;
        if (emails.Count > 0)
        {
            Or(c => c.Contacts.Any(x => x.Type == ContactType.Email && emails.Contains(x.Value)));
        }

        var phones = candidate.Phones;
        if (phones.Count > 0)
        {
            Or(c => c.Contacts.Any(x => x.Type == ContactType.Phone && phones.Contains(x.Value)));
        }

        var numbers = candidate.Identifications.Select(i => i.Number).ToList();
        if (numbers.Count > 0)
        {
            Or(c => c.Identifications.Any(i => numbers.Contains(i.Number)));
        }

        Where(any ?? (_ => false));
        AddOrderBy(c => c.Id);
        ApplyPaging(1, take);
        ApplyNoTracking();
    }
}

/// <summary>Finds existing customers of the tenant that may be the same party as a new registration.</summary>
public sealed class CustomerDuplicateDetector(IReadRepository<Customer, CustomerId> customers)
{
    public const int MaxMatches = 10;

    public async Task<IReadOnlyList<DuplicateMatch>> FindAsync(DuplicateCandidate candidate, CancellationToken cancellationToken)
    {
        var found = await customers.ListAsync(new PotentialDuplicatesSpec(candidate, take: MaxMatches * 5), cancellationToken);

        return found
            .Select(c => new DuplicateMatch(c.Id.Value, c.Number.Value, c.Type, c.Status, candidate.ReasonsToMatch(c)))
            .Where(m => m.Reasons.Count > 0)
            .OrderByDescending(m => m.IsDefinite)
            .ThenByDescending(m => m.Reasons.Count)
            .Take(MaxMatches)
            .ToList();
    }

    /// <summary>
    /// Stops a registration that duplicates an existing customer. Definite matches always stop it; likely matches
    /// stop it unless the caller has reviewed and acknowledged them.
    /// </summary>
    /// <returns>The acknowledged likely duplicates, to record with the registration.</returns>
    /// <exception cref="DuplicateCustomerException">A definite match, or unacknowledged likely matches.</exception>
    public async Task<IReadOnlyList<CustomerId>> EnsureMayRegisterAsync(
        DuplicateCandidate candidate,
        bool potentialDuplicatesAcknowledged,
        CancellationToken cancellationToken)
    {
        var matches = await FindAsync(candidate, cancellationToken);

        var definite = matches.Where(m => m.IsDefinite).ToList();
        if (definite.Count > 0)
        {
            throw new DuplicateCustomerException(definite, isDefinite: true);
        }

        if (matches.Count > 0 && !potentialDuplicatesAcknowledged)
        {
            throw new DuplicateCustomerException(matches, isDefinite: false);
        }

        return matches.Select(m => new CustomerId(m.CustomerId)).ToList();
    }
}
