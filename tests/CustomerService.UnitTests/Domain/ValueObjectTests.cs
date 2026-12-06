using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;
using FluentAssertions;

namespace CustomerService.UnitTests.Domain;

public class ValueObjectTests
{
    [Theory]
    [InlineData(" Jane.Doe@Example.COM ", "jane.doe@example.com")]
    [InlineData("a@b.co", "a@b.co")]
    public void Email_is_normalized(string input, string expected) =>
        Email.Create(input).Value.Should().Be(expected);

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("a@localhost")]
    [InlineData("Jane <jane@example.com>")]
    public void Email_rejects_invalid_values(string input) =>
        FluentActions.Invoking(() => Email.Create(input))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.email_invalid");

    [Theory]
    [InlineData("+65 6123-4567", "+6561234567")]
    [InlineData("+84 (28) 3822.1234", "+842838221234")]
    public void Phone_number_is_normalized_to_E164(string input, string expected) =>
        PhoneNumber.Create(input).Value.Should().Be(expected);

    [Theory]
    [InlineData("61234567")]       // no country code
    [InlineData("+0123456789")]    // country code cannot start with 0
    [InlineData("+1234")]          // too short
    [InlineData("+1234567890123456")] // more than 15 digits
    [InlineData("+65abc1234567")]
    public void Phone_number_rejects_invalid_values(string input) =>
        FluentActions.Invoking(() => PhoneNumber.Create(input))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.phone_invalid");

    [Fact]
    public void Person_name_trims_parts_and_treats_a_blank_middle_name_as_none()
    {
        var name = PersonName.Create("  Jane ", "  ", " Doe ");

        name.FirstName.Should().Be("Jane");
        name.MiddleName.Should().BeNull();
        name.FullName.Should().Be("Jane Doe");
        PersonName.Create("Jane", "Mary", "Doe").FullName.Should().Be("Jane Mary Doe");
    }

    [Fact]
    public void Person_name_requires_first_and_last_name() =>
        FluentActions.Invoking(() => PersonName.Create("Jane", null, " "))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.last_name_invalid");

    [Fact]
    public void Postal_address_upper_cases_the_country_and_compares_by_value()
    {
        var a = PostalAddress.Create("1 Raffles Place", null, "Singapore", null, "048616", "sg");
        var b = PostalAddress.Create("1 Raffles Place", "", "Singapore", null, "048616", "SG");

        a.CountryCode.Should().Be("SG");
        a.Should().Be(b);
    }

    [Theory]
    [InlineData("SGP")]
    [InlineData("S")]
    [InlineData("1A")]
    [InlineData(null)]
    public void Postal_address_rejects_invalid_country_codes(string? country) =>
        FluentActions.Invoking(() => PostalAddress.Create("1 Main St", null, "City", null, null, country))
            .Should().Throw<DomainException>().Which.Code.Should().Be("address.country_invalid");

    [Fact]
    public void Uuid7_ids_are_time_ordered()
    {
        var earlier = Uuid7.NewGuid(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var later = Uuid7.NewGuid(new DateTimeOffset(2026, 1, 1, 0, 0, 1, TimeSpan.Zero));

        string.CompareOrdinal(earlier.ToString(), later.ToString()).Should().BeNegative();
        earlier.ToString()[14].Should().Be('7');
    }
}
