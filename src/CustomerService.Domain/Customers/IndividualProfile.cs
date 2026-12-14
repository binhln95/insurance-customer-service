using CustomerService.Domain.Common;

namespace CustomerService.Domain.Customers;

/// <summary>The profile of an <see cref="CustomerType.Individual"/> customer: a natural person.</summary>
public sealed record IndividualProfile
{
    public const int MaxAgeYears = 130;

    private IndividualProfile(PersonName name, DateOnly dateOfBirth, Gender gender, string? nationality)
    {
        Name = name;
        DateOfBirth = dateOfBirth;
        Gender = gender;
        Nationality = nationality;
    }

    // Required by EF Core: an owned type that contains another owned type cannot be built through its constructor.
    private IndividualProfile()
    {
    }

    public PersonName Name { get; private set; } = null!;

    public DateOnly DateOfBirth { get; private set; }

    public Gender Gender { get; private set; }

    /// <summary>ISO 3166-1 alpha-2 country code, e.g. <c>SG</c>. Optional.</summary>
    public string? Nationality { get; private set; }

    public static IndividualProfile Create(PersonName name, DateOnly dateOfBirth, Gender gender, string? nationality, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(name);
        Guard.Utc(utcNow, nameof(utcNow));

        var today = DateOnly.FromDateTime(utcNow);
        if (dateOfBirth > today)
        {
            throw new DomainException("customer.date_of_birth_in_future", "Date of birth cannot be in the future.");
        }

        if (dateOfBirth < today.AddYears(-MaxAgeYears))
        {
            throw new DomainException("customer.date_of_birth_invalid", $"Date of birth cannot be more than {MaxAgeYears} years ago.");
        }

        if (!Enum.IsDefined(gender))
        {
            throw new DomainException("customer.gender_invalid", "Unknown gender.");
        }

        return new IndividualProfile(
            name,
            dateOfBirth,
            gender,
            Guard.OptionalCountryCode(nationality, "customer.nationality_invalid", "Nationality"));
    }

    /// <summary>Names of the fields that differ from <paramref name="other"/>, for events and the audit trail.</summary>
    internal IReadOnlyList<string> ChangedFields(IndividualProfile other)
    {
        var changed = new List<string>();
        if (Name.FirstName != other.Name.FirstName) changed.Add("firstName");
        if (Name.MiddleName != other.Name.MiddleName) changed.Add("middleName");
        if (Name.LastName != other.Name.LastName) changed.Add("lastName");
        if (DateOfBirth != other.DateOfBirth) changed.Add("dateOfBirth");
        if (Gender != other.Gender) changed.Add("gender");
        if (Nationality != other.Nationality) changed.Add("nationality");
        return changed;
    }

    /// <summary>The legal name and date of birth identify the person: changing them needs a reason.</summary>
    internal static bool IsHighImpact(string field) => field is "firstName" or "middleName" or "lastName" or "dateOfBirth";
}
