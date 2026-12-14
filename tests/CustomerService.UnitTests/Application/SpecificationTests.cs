using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using CustomerService.UnitTests.Domain;
using FluentAssertions;

namespace CustomerService.UnitTests.Application;

/// <summary>Specification criteria are plain expressions, so they can be checked in memory without a database.</summary>
public class SpecificationTests
{
    [Fact]
    public void Search_spec_combines_every_filter_with_AND()
    {
        var jane = CustomerTestData.ActiveIndividual("jane@example.com");
        var other = CustomerTestData.ActiveIndividual("other@example.com");
        other.Deactivate("Duplicate", CustomerTestData.Now);

        var spec = new CustomerSearchSpec(
            new CustomerSearchCriteria(Type: CustomerType.Individual, Name: "DO", Email: "jane@example.com", Status: CustomerStatus.Active),
            page: 1,
            pageSize: 10);
        var matches = spec.Criteria!.Compile();

        matches(jane).Should().BeTrue();
        matches(other).Should().BeFalse();
    }

    [Fact]
    public void Name_search_also_matches_the_trading_name()
    {
        var acme = CustomerTestData.NewCorporate();

        var matches = new CustomerSearchSpec(new CustomerSearchCriteria(Name: "acme"), 1, 10).Criteria!.Compile();
        matches(acme).Should().BeTrue();
        new CustomerSearchSpec(new CustomerSearchCriteria(Name: "zzz"), 1, 10).Criteria!.Compile()(acme).Should().BeFalse();
    }

    [Fact]
    public void Search_by_number_phone_and_identification()
    {
        var jane = CustomerTestData.NewIndividual();
        jane.AddContact(ContactType.Phone, "+6561234567", false, CustomerTestData.Now);
        jane.AddIdentification(IdentificationType.NationalId, "S1234567D", "SG", null, CustomerTestData.Now);

        new CustomerSearchSpec(new CustomerSearchCriteria(CustomerNumber: jane.Number), 1, 10).Criteria!.Compile()(jane).Should().BeTrue();
        new CustomerSearchSpec(new CustomerSearchCriteria(Phone: "+6561234567"), 1, 10).Criteria!.Compile()(jane).Should().BeTrue();
        new CustomerSearchSpec(new CustomerSearchCriteria(IdentificationNumber: "S1234567D"), 1, 10).Criteria!.Compile()(jane).Should().BeTrue();
        new CustomerSearchSpec(new CustomerSearchCriteria(IdentificationNumber: "X"), 1, 10).Criteria!.Compile()(jane).Should().BeFalse();
    }

    [Fact]
    public void Search_spec_pages_and_sorts_by_display_name_then_id()
    {
        var spec = new CustomerSearchSpec(new CustomerSearchCriteria(), page: 3, pageSize: 20);

        spec.Criteria.Should().BeNull();
        spec.Skip.Should().Be(40);
        spec.Take.Should().Be(20);
        spec.OrderBy.Should().HaveCount(2);
        spec.AsNoTracking.Should().BeTrue();
    }

    [Fact]
    public void Identification_spec_can_exclude_the_customer_being_edited()
    {
        var jane = CustomerTestData.NewIndividual();
        jane.AddIdentification(IdentificationType.Passport, "E1234567", "SG", null, CustomerTestData.Now);

        new CustomerWithIdentificationSpec(IdentificationType.Passport, "E1234567", "SG").Criteria!.Compile()(jane).Should().BeTrue();
        new CustomerWithIdentificationSpec(IdentificationType.Passport, "E1234567", "SG", jane.Id).Criteria!.Compile()(jane).Should().BeFalse();
        new CustomerWithIdentificationSpec(IdentificationType.Passport, "E1234567", "MY").Criteria!.Compile()(jane).Should().BeFalse();
    }

    [Fact]
    public void All_customers_spec_is_unpaged_sorted_and_filters_by_status()
    {
        var active = CustomerTestData.ActiveIndividual();
        var registered = CustomerTestData.NewIndividual();

        var everyone = new AllCustomersSpec();
        everyone.Criteria.Should().BeNull();
        everyone.Skip.Should().BeNull();
        everyone.Take.Should().BeNull();
        everyone.OrderBy.Should().HaveCount(2);

        var onlyActive = new AllCustomersSpec(CustomerStatus.Active).Criteria!.Compile();
        onlyActive(active).Should().BeTrue();
        onlyActive(registered).Should().BeFalse();
    }
}
