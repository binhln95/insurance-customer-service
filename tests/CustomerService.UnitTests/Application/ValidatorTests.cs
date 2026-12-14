using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Lifecycle;
using CustomerService.Application.Features.Customers.Queries;
using CustomerService.Application.Features.Customers.Registration;
using CustomerService.Domain.Customers;
using FluentAssertions;

namespace CustomerService.UnitTests.Application;

public class ValidatorTests
{
    [Fact]
    public void Individual_registration_validator_reports_every_invalid_field()
    {
        var command = new RegisterIndividualCustomerCommand(
            "", null, new string('x', 101), default, (Gender)42, "SGP",
            Contacts: [new ContactInput(ContactType.Email, "not-an-email")],
            Addresses: [new AddressInput(AddressType.Residential, "", null, "City", null, null, "SGP")]);

        var result = new RegisterIndividualCustomerCommandValidator().Validate(command);

        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(
            "FirstName", "LastName", "DateOfBirth", "Gender", "Nationality", "Contacts[0].Value", "Addresses[0].Line1", "Addresses[0].CountryCode");
    }

    [Fact]
    public void Corporate_registration_validator_requires_the_legal_identity()
    {
        var result = new RegisterCorporateCustomerCommandValidator().Validate(new RegisterCorporateCustomerCommand("", null, "", "", null, null));

        result.Errors.Select(e => e.PropertyName).Distinct().Should().BeEquivalentTo("LegalName", "RegistrationNumber", "RegistrationCountry");
    }

    [Fact]
    public void Registration_validator_accepts_a_minimal_command()
    {
        var command = new RegisterIndividualCustomerCommand("Jane", null, "Doe", new DateOnly(1990, 1, 1), Gender.Female, null);

        new RegisterIndividualCustomerCommandValidator().Validate(command).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Deactivation_requires_a_reason() =>
        new DeactivateCustomerCommandValidator().Validate(new DeactivateCustomerCommand(Guid.NewGuid(), "")).IsValid.Should().BeFalse();

    [Fact]
    public void Duplicate_check_takes_exactly_one_registration()
    {
        var validator = new FindPotentialDuplicatesQueryValidator();
        var individual = new RegisterIndividualCustomerCommand("Jane", null, "Doe", new DateOnly(1990, 1, 1), Gender.Female, null);
        var corporate = new RegisterCorporateCustomerCommand("Acme", null, "123", "SG", null, null);

        validator.Validate(new FindPotentialDuplicatesQuery(null, null)).IsValid.Should().BeFalse();
        validator.Validate(new FindPotentialDuplicatesQuery(individual, corporate)).IsValid.Should().BeFalse();
        validator.Validate(new FindPotentialDuplicatesQuery(individual, null)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Search_validator_bounds_paging(int page, int pageSize) =>
        new SearchCustomersQueryValidator().Validate(new SearchCustomersQuery(Page: page, PageSize: pageSize))
            .IsValid.Should().BeFalse();
}
