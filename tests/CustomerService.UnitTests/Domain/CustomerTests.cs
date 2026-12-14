using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;
using FluentAssertions;
using static CustomerService.UnitTests.Domain.CustomerTestData;

namespace CustomerService.UnitTests.Domain;

public class CustomerRegistrationTests
{
    [Fact]
    public void Individual_registration_starts_in_registered_with_a_number_and_raises_an_event()
    {
        var number = NextNumber();

        var customer = Customer.RegisterIndividual(TenantId, number, Person(), Now);

        customer.Type.Should().Be(CustomerType.Individual);
        customer.Status.Should().Be(CustomerStatus.Registered);
        customer.IsActive.Should().BeFalse();
        customer.Number.Should().Be(number);
        customer.DisplayName.Should().Be("Jane Doe");
        customer.Individual.Should().NotBeNull();
        customer.Corporate.Should().BeNull();
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeEquivalentTo(
            new { CustomerId = customer.Id, TenantId, CustomerNumber = number, CustomerType = CustomerType.Individual });
    }

    [Fact]
    public void Corporate_registration_uses_the_legal_name_as_display_name()
    {
        var customer = Customer.RegisterCorporate(TenantId, NextNumber(), Company(), Now);

        customer.Type.Should().Be(CustomerType.Corporate);
        customer.DisplayName.Should().Be("Acme Pte. Ltd.");
        customer.Corporate!.RegistrationNumber.Should().Be("201912345K");
        customer.Corporate.TaxIdentificationNumber.Should().Be("M212345678", "separators are removed");
        customer.Individual.Should().BeNull();
    }

    [Fact]
    public void Acknowledged_duplicates_are_recorded_in_the_registration_event()
    {
        var other = CustomerId.New();

        var customer = Customer.RegisterIndividual(TenantId, NextNumber(), Person(), Now, [other]);

        customer.DomainEvents.OfType<CustomerRegisteredDomainEvent>().Single().AcknowledgedDuplicateOf.Should().Equal(other);
    }

    [Fact]
    public void A_customer_must_belong_to_a_tenant()
    {
        var act = () => Customer.RegisterIndividual(Guid.Empty, NextNumber(), Person(), Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.tenant_required");
    }
}

public class CustomerLifecycleTests
{
    [Fact]
    public void Activation_requires_a_contact_and_an_address()
    {
        var customer = NewIndividual();

        var act = () => customer.Activate(Now);

        act.Should().Throw<DomainException>()
            .Where(e => e.Code == "customer.activation_requirements_not_met" && e.Message.Contains("contact") && e.Message.Contains("address"));
    }

    [Fact]
    public void A_corporate_customer_needs_a_registered_address_to_activate()
    {
        var customer = NewCorporate();
        customer.AddContact(ContactType.Email, "finance@acme.example.com", false, Now);
        customer.AddAddress(AddressType.Mailing, Address(), false, Now);

        var act = () => customer.Activate(Now);
        act.Should().Throw<DomainException>().Which.Message.Should().Contain("registered address");

        customer.AddAddress(AddressType.Registered, Address("2 Shenton Way"), false, Now);
        customer.Activate(Now);
        customer.Status.Should().Be(CustomerStatus.Active);
    }

    [Fact]
    public void Activation_moves_registered_to_active_once()
    {
        var customer = NewIndividual();
        customer.AddContact(ContactType.Phone, "+65 6123 4567", false, Now);
        customer.AddAddress(AddressType.Residential, Address(), false, Now);
        customer.ClearDomainEvents();

        customer.Activate(Now);
        customer.Activate(Now);

        customer.IsActive.Should().BeTrue();
        customer.ActivatedAt.Should().Be(Now);
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerActivatedDomainEvent>()
            .Which.PreviousStatus.Should().Be(CustomerStatus.Registered);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Deactivation_works_from_registered_and_active_and_is_idempotent(bool activeFirst)
    {
        var customer = activeFirst ? ActiveIndividual() : NewIndividual();

        customer.Deactivate("  Customer request  ", Now);
        customer.Deactivate("Again", Now);

        customer.Status.Should().Be(CustomerStatus.Inactive);
        customer.DeactivationReason.Should().Be("Customer request");
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerDeactivatedDomainEvent>()
            .Which.Reason.Should().Be("Customer request");
    }

    [Fact]
    public void Deactivation_requires_a_reason()
    {
        var act = () => ActiveIndividual().Deactivate(" ", Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");
    }

    [Fact]
    public void An_inactive_customer_is_read_only_and_cannot_be_activated()
    {
        var customer = ActiveIndividual();
        customer.Deactivate("Duplicate record", Now);

        customer.Invoking(c => c.AddContact(ContactType.Email, "new@example.com", false, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.inactive");
        customer.Invoking(c => c.UpdateIndividualProfile(Person(gender: Gender.Other), null, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.inactive");
        customer.Invoking(c => c.Activate(Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.inactive");
    }

    [Fact]
    public void Reactivation_needs_an_inactive_customer_and_a_reason()
    {
        var customer = ActiveIndividual();
        customer.Invoking(c => c.Reactivate("Back", Now)).Should().Throw<DomainException>().Which.Code.Should().Be("customer.not_inactive");

        customer.Deactivate("Moved away", Now);
        customer.Invoking(c => c.Reactivate("", Now)).Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");
        customer.ClearDomainEvents();

        customer.Reactivate("Moved back", Now);

        customer.Status.Should().Be(CustomerStatus.Active);
        customer.DeactivationReason.Should().BeNull();
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerActivatedDomainEvent>()
            .Which.Should().BeEquivalentTo(new { PreviousStatus = CustomerStatus.Inactive, Reason = "Moved back" });
    }
}

public class CustomerProfileTests
{
    [Fact]
    public void Changing_the_legal_name_requires_a_reason()
    {
        var customer = ActiveIndividual();
        var renamed = Person(last: "Smith");

        customer.Invoking(c => c.UpdateIndividualProfile(renamed, null, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");

        customer.UpdateIndividualProfile(renamed, "Marriage", Now);

        customer.DisplayName.Should().Be("Jane Smith");
        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerProfileUpdatedDomainEvent>()
            .Which.Should().BeEquivalentTo(new { ChangedFields = new[] { "lastName" }, Reason = "Marriage" });
    }

    [Fact]
    public void Ordinary_profile_changes_need_no_reason_and_no_change_raises_no_event()
    {
        var customer = ActiveIndividual();

        customer.UpdateIndividualProfile(Person(), null, Now);
        customer.DomainEvents.Should().BeEmpty();

        customer.UpdateIndividualProfile(Person(gender: Gender.Unspecified, nationality: "VN"), null, Now);
        customer.DomainEvents.OfType<CustomerProfileUpdatedDomainEvent>().Single().ChangedFields.Should().BeEquivalentTo("gender", "nationality");
    }

    [Fact]
    public void Corporate_registration_number_change_requires_a_reason()
    {
        var customer = NewCorporate();

        customer.Invoking(c => c.UpdateCorporateProfile(Company(registrationNumber: "202099999Z"), null, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");

        customer.UpdateCorporateProfile(Company(registrationNumber: "202099999Z"), "Registry correction", Now);
        customer.Corporate!.RegistrationNumber.Should().Be("202099999Z");
    }

    [Fact]
    public void Profile_operations_apply_to_their_customer_type_only()
    {
        NewCorporate().Invoking(c => c.UpdateIndividualProfile(Person(), null, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.type_mismatch");
    }

    [Fact]
    public void Date_of_birth_cannot_be_in_the_future()
    {
        var act = () => IndividualProfile.Create(PersonName.Create("A", null, "B"), DateOnly.FromDateTime(Now).AddDays(1), Gender.Male, null, Now);

        act.Should().Throw<DomainException>().Which.Code.Should().Be("customer.date_of_birth_in_future");
    }
}

public class CustomerContactTests
{
    [Fact]
    public void The_first_contact_of_each_type_is_primary_and_values_are_normalized()
    {
        var customer = NewIndividual();

        var email = customer.AddContact(ContactType.Email, " Jane@Example.COM ", false, Now);
        var phone = customer.AddContact(ContactType.Phone, "+65 6123-4567", false, Now);
        var second = customer.AddContact(ContactType.Email, "jane.work@example.com", false, Now);

        email.Value.Should().Be("jane@example.com");
        phone.Value.Should().Be("+6561234567");
        email.IsPrimary.Should().BeTrue();
        phone.IsPrimary.Should().BeTrue();
        second.IsPrimary.Should().BeFalse();
        customer.PrimaryContact(ContactType.Email).Should().Be(email);
    }

    [Fact]
    public void The_same_contact_cannot_be_added_twice()
    {
        var customer = NewIndividual();
        customer.AddContact(ContactType.Email, "jane@example.com", false, Now);

        customer.Invoking(c => c.AddContact(ContactType.Email, "JANE@example.com", false, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.contact_duplicate");
    }

    [Fact]
    public void Removing_the_primary_promotes_the_next_contact_of_that_type()
    {
        var customer = NewIndividual();
        var first = customer.AddContact(ContactType.Email, "a@example.com", false, Now);
        var second = customer.AddContact(ContactType.Email, "b@example.com", false, Now);

        customer.RemoveContact(first.Id, Now);

        second.IsPrimary.Should().BeTrue();
        customer.DomainEvents.OfType<CustomerContactUpdatedDomainEvent>().Select(e => e.Change)
            .Should().EndWith([ChangeKind.Removed, ChangeKind.PrimaryChanged]);
    }

    [Fact]
    public void An_active_customer_keeps_at_least_one_contact()
    {
        var customer = ActiveIndividual();

        customer.Invoking(c => c.RemoveContact(c.Contacts[0].Id, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.contact_required");
    }

    [Fact]
    public void Set_primary_moves_the_flag_within_the_type()
    {
        var customer = NewIndividual();
        var first = customer.AddContact(ContactType.Email, "a@example.com", false, Now);
        var second = customer.AddContact(ContactType.Email, "b@example.com", false, Now);

        customer.SetPrimaryContact(second.Id, Now);

        first.IsPrimary.Should().BeFalse();
        second.IsPrimary.Should().BeTrue();
    }
}

public class CustomerAddressTests
{
    [Fact]
    public void Exactly_one_address_is_primary()
    {
        var customer = NewIndividual();
        var first = customer.AddAddress(AddressType.Residential, Address("1 A St"), false, Now);
        var second = customer.AddAddress(AddressType.Mailing, Address("2 B St"), makePrimary: true, Now);

        first.IsPrimary.Should().BeFalse();
        second.IsPrimary.Should().BeTrue();

        customer.RemoveAddress(second.Id, Now);
        first.IsPrimary.Should().BeTrue();
    }

    [Fact]
    public void An_active_customer_keeps_at_least_one_address()
    {
        var customer = ActiveIndividual();

        customer.Invoking(c => c.RemoveAddress(c.Addresses[0].Id, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.address_required");
    }

    [Fact]
    public void An_active_corporate_customer_keeps_its_registered_address()
    {
        var customer = NewCorporate();
        customer.AddContact(ContactType.Email, "finance@acme.example.com", false, Now);
        var registered = customer.AddAddress(AddressType.Registered, Address(), false, Now);
        customer.AddAddress(AddressType.Mailing, Address("PO Box 1"), false, Now);
        customer.Activate(Now);

        customer.Invoking(c => c.RemoveAddress(registered.Id, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.registered_address_required");
        customer.Invoking(c => c.UpdateAddress(registered.Id, AddressType.Mailing, Address(), Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.registered_address_required");
    }

    [Fact]
    public void Address_count_is_limited()
    {
        var customer = NewIndividual();
        for (var i = 0; i < Customer.MaxAddresses; i++)
        {
            customer.AddAddress(AddressType.Other, Address($"{i} Road"), false, Now);
        }

        customer.Invoking(c => c.AddAddress(AddressType.Other, Address("One too many"), false, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.too_many_addresses");
    }
}

public class CustomerIdentificationTests
{
    [Fact]
    public void Identification_numbers_are_normalized_and_masked()
    {
        var customer = NewIndividual();

        var id = customer.AddIdentification(IdentificationType.NationalId, "s1234567-d", "sg", null, Now);

        id.Number.Should().Be("S1234567D");
        id.IssuingCountry.Should().Be("SG");
        id.MaskedNumber.Should().Be("*****567D");
    }

    [Fact]
    public void The_same_document_cannot_be_recorded_twice()
    {
        var customer = NewIndividual();
        customer.AddIdentification(IdentificationType.Passport, "E1234567", "SG", new DateOnly(2030, 1, 1), Now);

        customer.Invoking(c => c.AddIdentification(IdentificationType.Passport, "e 1234567", "SG", null, Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.identification_duplicate");
    }

    [Fact]
    public void Changing_or_removing_an_identification_requires_a_reason()
    {
        var customer = NewIndividual();
        var id = customer.AddIdentification(IdentificationType.Passport, "E1234567", "SG", null, Now);

        customer.Invoking(c => c.UpdateIdentification(id.Id, "E7654321", "SG", null, "", Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");
        customer.Invoking(c => c.RemoveIdentification(id.Id, " ", Now))
            .Should().Throw<DomainException>().Which.Code.Should().Be("customer.reason_required");

        customer.ClearDomainEvents();
        customer.UpdateIdentification(id.Id, "E7654321", "SG", null, "Passport renewed", Now);

        customer.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CustomerIdentificationUpdatedDomainEvent>()
            .Which.Should().BeEquivalentTo(new { Change = ChangeKind.Updated, Reason = "Passport renewed" });
    }

    [Fact]
    public void Invalid_identification_numbers_are_rejected_without_echoing_them()
    {
        var act = () => NewIndividual().AddIdentification(IdentificationType.NationalId, "S123#567D", "SG", null, Now);

        act.Should().Throw<DomainException>().Which.Message.Should().NotContain("S123");
    }
}

public class CustomerNumberTests
{
    [Fact]
    public void Numbers_are_zero_padded_and_parsed_back()
    {
        CustomerNumber.FromSequence(42).Value.Should().Be("CUS-00000042");
        CustomerNumber.FromSequence(123_456_789).Value.Should().Be("CUS-123456789");
        CustomerNumber.Create(" cus-00000042 ").Should().Be(CustomerNumber.FromSequence(42));
    }

    [Theory]
    [InlineData("")]
    [InlineData("42")]
    [InlineData("CUS-42")]
    [InlineData("ABC-00000042")]
    public void Malformed_numbers_are_rejected(string value) =>
        FluentActions.Invoking(() => CustomerNumber.Create(value)).Should().Throw<DomainException>();
}
