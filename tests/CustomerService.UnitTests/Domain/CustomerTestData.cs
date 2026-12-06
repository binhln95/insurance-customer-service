using CustomerService.Domain.Customers;

namespace CustomerService.UnitTests.Domain;

internal static class CustomerTestData
{
    public static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    public static readonly Guid TenantId = Guid.Parse("0190a000-0000-7000-8000-000000000001");

    public static Customer NewCustomer(string email = "jane.doe@example.com")
    {
        var customer = Customer.Register(
            TenantId,
            PersonName.Create("Jane", null, "Doe"),
            new DateOnly(1990, 5, 17),
            Gender.Female,
            Email.Create(email),
            PhoneNumber.Create("+6561234567"),
            Now);
        customer.ClearDomainEvents();
        return customer;
    }

    public static PostalAddress Address(string line1 = "1 Raffles Place") =>
        PostalAddress.Create(line1, null, "Singapore", null, "048616", "SG");
}
