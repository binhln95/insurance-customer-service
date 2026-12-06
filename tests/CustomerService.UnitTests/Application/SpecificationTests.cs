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
        var jane = CustomerTestData.NewCustomer("jane@example.com");
        var other = CustomerTestData.NewCustomer("other@example.com");
        other.Deactivate("Duplicate", CustomerTestData.Now);

        var spec = new CustomerSearchSpec("DO", Email.Create("jane@example.com"), CustomerStatus.Active, page: 1, pageSize: 10);
        var matches = spec.Criteria!.Compile();

        matches(jane).Should().BeTrue();
        matches(other).Should().BeFalse();
    }

    [Fact]
    public void Search_spec_pages_and_sorts_by_name_then_id()
    {
        var spec = new CustomerSearchSpec(null, null, null, page: 3, pageSize: 20);

        spec.Criteria.Should().BeNull();
        spec.Skip.Should().Be(40);
        spec.Take.Should().Be(20);
        spec.OrderBy.Should().HaveCount(3);
        spec.AsNoTracking.Should().BeTrue();
    }

    [Fact]
    public void Email_spec_can_exclude_the_customer_being_edited()
    {
        var jane = CustomerTestData.NewCustomer("jane@example.com");

        new CustomerByEmailSpec(jane.Email).Criteria!.Compile()(jane).Should().BeTrue();
        new CustomerByEmailSpec(jane.Email, jane.Id).Criteria!.Compile()(jane).Should().BeFalse();
    }

    [Fact]
    public void All_customers_spec_is_unpaged_sorted_and_filters_by_status()
    {
        var active = CustomerTestData.NewCustomer();
        var inactive = CustomerTestData.NewCustomer("other@example.com");
        inactive.Deactivate("Duplicate", CustomerTestData.Now);

        var everyone = new AllCustomersSpec();
        everyone.Criteria.Should().BeNull();
        everyone.Skip.Should().BeNull();
        everyone.Take.Should().BeNull();
        everyone.OrderBy.Should().HaveCount(3);

        var onlyActive = new AllCustomersSpec(CustomerStatus.Active).Criteria!.Compile();
        onlyActive(active).Should().BeTrue();
        onlyActive(inactive).Should().BeFalse();
    }
}
