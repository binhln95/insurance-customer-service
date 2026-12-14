using CustomerService.Domain.Customers;

namespace CustomerService.UnitTests.Domain;

internal static class CustomerTestData
{
    public static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    public static readonly Guid TenantId = Guid.Parse("0190a000-0000-7000-8000-000000000001");

    private static long _sequence;

    public static CustomerNumber NextNumber() => CustomerNumber.FromSequence(Interlocked.Increment(ref _sequence));

    public static IndividualProfile Person(string first = "Jane", string last = "Doe", Gender gender = Gender.Female, string? nationality = "SG") =>
        IndividualProfile.Create(PersonName.Create(first, null, last), new DateOnly(1990, 5, 17), gender, nationality, Now);

    public static CorporateProfile Company(string legalName = "Acme Pte. Ltd.", string registrationNumber = "201912345K") =>
        CorporateProfile.Create(legalName, "Acme", registrationNumber, "SG", "M2-1234567-8", new DateOnly(2019, 4, 1), Now);

    /// <summary>A registered individual with no contacts or addresses; events cleared.</summary>
    public static Customer NewIndividual(IndividualProfile? profile = null)
    {
        var customer = Customer.RegisterIndividual(TenantId, NextNumber(), profile ?? Person(), Now);
        customer.ClearDomainEvents();
        return customer;
    }

    /// <summary>A registered corporate customer with no contacts or addresses; events cleared.</summary>
    public static Customer NewCorporate(CorporateProfile? profile = null)
    {
        var customer = Customer.RegisterCorporate(TenantId, NextNumber(), profile ?? Company(), Now);
        customer.ClearDomainEvents();
        return customer;
    }

    /// <summary>An active individual with one email and one residential address; events cleared.</summary>
    public static Customer ActiveIndividual(string email = "jane.doe@example.com")
    {
        var customer = NewIndividual();
        customer.AddContact(ContactType.Email, email, false, Now);
        customer.AddAddress(AddressType.Residential, Address(), false, Now);
        customer.Activate(Now);
        customer.ClearDomainEvents();
        return customer;
    }

    public static PostalAddress Address(string line1 = "1 Raffles Place") =>
        PostalAddress.Create(line1, null, "Singapore", null, "048616", "SG");
}
