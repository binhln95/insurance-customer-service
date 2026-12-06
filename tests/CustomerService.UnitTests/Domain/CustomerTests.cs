using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;
using FluentAssertions;
using static CustomerService.UnitTests.Domain.CustomerTestData;

namespace CustomerService.UnitTests.Domain;

public class CustomerTests
{
    [Fact]
    public void Register_creates_an_active_customer_and_raises_an_event()
    {
        var customer = Customer.Register(
            TenantId, PersonName.Create("Jane", "M", "Doe"), new DateOnly(1990, 5, 17), Gender.Female,
            Email.Create("Jane.Doe@Example.com"), null, Now);

        customer.Status.Should().Be(CustomerStatus.Active);
        customer.TenantId.Should().Be(TenantId);
        customer.Email.Value.Should().Be("jane.doe@example.com");
        customer.Addresses.Should().BeEmpty();
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerRegisteredDomainEvent>();
    }

    [Fact]
    public void Register_rejects_a_date_of_birth_in_the_future()
    {
        var act = () => Customer.Register(
            TenantId, PersonName.Create("A", null, "B"), DateOnly.FromDateTime(Now).AddDays(1), Gender.Unspecified,
            Email.Create("a@b.co"), null, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.date_of_birth_in_future");
    }

    [Fact]
    public void Register_requires_a_tenant()
    {
        var act = () => Customer.Register(
            Guid.Empty, PersonName.Create("A", null, "B"), new DateOnly(1990, 1, 1), Gender.Unspecified,
            Email.Create("a@b.co"), null, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.tenant_required");
    }

    [Fact]
    public void First_address_becomes_primary_even_when_not_requested()
    {
        var customer = NewCustomer();

        var address = customer.AddAddress(AddressType.Residential, Address(), makePrimary: false, Now);

        address.IsPrimary.Should().BeTrue();
        customer.PrimaryAddress.Should().Be(address);
        customer.DomainEvents.Should().Contain(e => e is CustomerPrimaryAddressChangedDomainEvent);
    }

    [Fact]
    public void Adding_a_primary_address_demotes_the_previous_one()
    {
        var customer = NewCustomer();
        var first = customer.AddAddress(AddressType.Residential, Address("1 First St"), false, Now);

        var second = customer.AddAddress(AddressType.Mailing, Address("2 Second St"), makePrimary: true, Now);

        first.IsPrimary.Should().BeFalse();
        second.IsPrimary.Should().BeTrue();
        customer.Addresses.Count(a => a.IsPrimary).Should().Be(1);
    }

    [Fact]
    public void Removing_the_primary_address_promotes_the_oldest_remaining_one()
    {
        var customer = NewCustomer();
        var first = customer.AddAddress(AddressType.Residential, Address("1 First St"), false, Now);
        var second = customer.AddAddress(AddressType.Mailing, Address("2 Second St"), false, Now);
        customer.AddAddress(AddressType.Work, Address("3 Third St"), false, Now);

        customer.RemoveAddress(first.Id, Now);

        customer.Addresses.Should().HaveCount(2);
        customer.PrimaryAddress.Should().Be(second);
    }

    [Fact]
    public void Set_primary_address_switches_the_primary()
    {
        var customer = NewCustomer();
        var first = customer.AddAddress(AddressType.Residential, Address("1 First St"), false, Now);
        var second = customer.AddAddress(AddressType.Mailing, Address("2 Second St"), false, Now);

        customer.SetPrimaryAddress(second.Id, Now);

        first.IsPrimary.Should().BeFalse();
        second.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void Address_limit_is_enforced()
    {
        var customer = NewCustomer();
        for (var i = 0; i < Customer.MaxAddresses; i++)
        {
            customer.AddAddress(AddressType.Residential, Address($"{i} Street"), false, Now);
        }

        var act = () => customer.AddAddress(AddressType.Residential, Address("One too many"), false, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.too_many_addresses");
    }

    [Fact]
    public void Unknown_address_is_rejected()
    {
        var customer = NewCustomer();

        var act = () => customer.RemoveAddress(AddressId.New(), Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.address_not_found");
    }

    [Fact]
    public void Unchanged_details_raise_no_event()
    {
        var customer = NewCustomer();

        customer.UpdatePersonalDetails(customer.Name, customer.DateOfBirth, customer.Gender, Now);
        customer.ChangeContactDetails(customer.Email, customer.PhoneNumber, Now);

        customer.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Changed_contact_details_raise_an_event_without_personal_data()
    {
        var customer = NewCustomer();

        customer.ChangeContactDetails(Email.Create("new@example.com"), null, Now);

        customer.Email.Value.Should().Be("new@example.com");
        customer.PhoneNumber.Should().BeNull();
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerContactDetailsChangedDomainEvent>();
    }

    [Fact]
    public void Deactivated_customer_cannot_be_changed_until_reactivated()
    {
        var customer = NewCustomer();
        customer.Deactivate("Duplicate record", Now);

        var act = () => customer.ChangeContactDetails(Email.Create("x@example.com"), null, Now);
        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.deactivated");

        customer.Reactivate(Now);
        act.Should().NotThrow();
    }

    [Fact]
    public void Deactivate_records_reason_and_is_idempotent()
    {
        var customer = NewCustomer();

        customer.Deactivate("  Duplicate record  ", Now);
        customer.Deactivate("Another reason", Now.AddHours(1));

        customer.Status.Should().Be(CustomerStatus.Deactivated);
        customer.DeactivationReason.Should().Be("Duplicate record");
        customer.DeactivatedAt.Should().Be(Now);
        customer.DomainEvents.OfType<CustomerDeactivatedDomainEvent>().Should().ContainSingle();
    }

    [Fact]
    public void Reactivate_clears_deactivation_details()
    {
        var customer = NewCustomer();
        customer.Deactivate("Duplicate record", Now);

        customer.Reactivate(Now);

        customer.IsActive.Should().BeTrue();
        customer.DeactivatedAt.Should().BeNull();
        customer.DeactivationReason.Should().BeNull();
    }

    [Fact]
    public void Entities_with_the_same_id_are_equal()
    {
        var customer = NewCustomer();
        var address = customer.AddAddress(AddressType.Residential, Address(), false, Now);

        customer.Addresses.Single().Should().Be(address);
        customer.Should().NotBe(NewCustomer());
    }
}
