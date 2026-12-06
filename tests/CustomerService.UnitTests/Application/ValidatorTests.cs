using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.RegisterCustomer;
using CustomerService.Application.Features.Customers.SearchCustomers;
using CustomerService.Domain.Customers;
using FluentAssertions;

namespace CustomerService.UnitTests.Application;

public class ValidatorTests
{
    [Fact]
    public void Register_validator_reports_every_invalid_field()
    {
        var command = new RegisterCustomerCommand(
            "", null, new string('x', 101), default, (Gender)42, "not-an-email", null,
            new AddressInput(AddressType.Residential, "", null, "City", null, null, "SGP"));

        var result = new RegisterCustomerCommandValidator().Validate(command);

        result.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo(
            "FirstName", "LastName", "DateOfBirth", "Gender", "Email", "Address.Line1", "Address.CountryCode");
    }

    [Fact]
    public void Register_validator_accepts_a_valid_command_without_address()
    {
        var command = new RegisterCustomerCommand("Jane", null, "Doe", new DateOnly(1990, 1, 1), Gender.Female, "jane@example.com", null, null);

        new RegisterCustomerCommandValidator().Validate(command).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Search_validator_bounds_paging(int page, int pageSize) =>
        new SearchCustomersQueryValidator().Validate(new SearchCustomersQuery(null, null, null, page, pageSize))
            .IsValid.Should().BeFalse();
}
