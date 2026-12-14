using System.Text.Json;
using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Application.Features.Customers.Duplicates;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence;
using CustomerService.Infrastructure.Persistence.Numbering;
using CustomerService.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace CustomerService.IntegrationTests.Persistence;

/// <summary>The open-generic <see cref="Repository{TAggregate, TId}"/> and <see cref="CustomerDbContext"/> against real Postgres.</summary>
[Collection(PostgresCollection.Name)]
public class GenericRepositoryTests(PostgresFixture fixture)
{
    // Each test uses its own tenant, so tests do not see each other's rows.
    private readonly Guid _tenant = Guid.NewGuid();

    private DateTime Now => fixture.Clock.UtcNow;

    private static Repository<Customer, CustomerId> Repo(CustomerDbContext db) => new(db);

    private async Task<CustomerNumber> NextNumberAsync(Guid tenant)
    {
        await using var db = fixture.CreateContext(tenant);
        return await new CustomerNumberGenerator(db).NextAsync(tenant);
    }

    private async Task<Customer> SeedIndividualAsync(string first = "Jane", string last = "Doe", Guid? tenant = null, bool activate = true)
    {
        var tenantId = tenant ?? _tenant;
        var customer = Customer.RegisterIndividual(
            tenantId,
            await NextNumberAsync(tenantId),
            IndividualProfile.Create(PersonName.Create(first, null, last), new DateOnly(1990, 5, 17), Gender.Female, "SG", Now),
            Now);
        customer.AddContact(ContactType.Email, $"{first}.{last}.{Guid.NewGuid():N}@example.com", false, Now);
        customer.AddContact(ContactType.Phone, "+6561234567", false, Now);
        customer.AddAddress(AddressType.Residential, PostalAddress.Create("1 Raffles Place", null, "Singapore", null, "048616", "SG"), false, Now);
        if (activate)
        {
            customer.Activate(Now);
        }

        await using var db = fixture.CreateContext(tenantId);
        Repo(db).Add(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    private async Task<Customer> SeedCorporateAsync(string registrationNumber, Guid? tenant = null)
    {
        var tenantId = tenant ?? _tenant;
        var customer = Customer.RegisterCorporate(
            tenantId,
            await NextNumberAsync(tenantId),
            CorporateProfile.Create("Acme Pte. Ltd.", "Acme", registrationNumber, "SG", null, new DateOnly(2019, 4, 1), Now),
            Now);

        await using var db = fixture.CreateContext(tenantId);
        Repo(db).Add(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    [Fact]
    public async Task Individual_aggregate_round_trips_with_profile_and_children()
    {
        var customer = await SeedIndividualAsync();

        await using var db = fixture.CreateContext(_tenant);
        var loaded = await Repo(db).GetByIdAsync(customer.Id);

        loaded.Should().NotBeNull();
        loaded!.Type.Should().Be(CustomerType.Individual);
        loaded.Status.Should().Be(CustomerStatus.Active);
        loaded.Number.Should().Be(customer.Number);
        loaded.Individual.Should().Be(customer.Individual);
        loaded.Corporate.Should().BeNull();
        loaded.Contacts.Should().HaveCount(2);
        loaded.Addresses.Should().ContainSingle().Which.Address.CountryCode.Should().Be("SG");
        db.Entry(loaded).Property<long>(CustomerDbContext.Version).CurrentValue.Should().Be(1);
    }

    [Fact]
    public async Task Corporate_aggregate_round_trips_and_profile_changes_are_saved()
    {
        var customer = await SeedCorporateAsync("201900001A");

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = (await Repo(db).GetByIdAsync(customer.Id))!;
            loaded.Corporate!.TradingName.Should().Be("Acme");
            loaded.Individual.Should().BeNull();

            loaded.UpdateCorporateProfile(
                CorporateProfile.Create("Acme Holdings Pte. Ltd.", null, "201900001A", "SG", null, new DateOnly(2019, 4, 1), Now),
                "Name change filed with the registry",
                Now);
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext(_tenant);
        var reloaded = (await Repo(verify).GetByIdAsync(customer.Id))!;
        reloaded.DisplayName.Should().Be("Acme Holdings Pte. Ltd.");
        reloaded.Corporate!.TradingName.Should().BeNull();
    }

    [Fact]
    public async Task Customer_numbers_are_sequential_per_tenant()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();

        var first = await NextNumberAsync(tenantA);
        var second = await NextNumberAsync(tenantA);
        var otherTenant = await NextNumberAsync(tenantB);

        first.Value.Should().Be("CUS-00000001");
        second.Value.Should().Be("CUS-00000002");
        otherTenant.Value.Should().Be("CUS-00000001");
    }

    [Fact]
    public async Task Concurrent_number_requests_never_collide()
    {
        var tenant = Guid.NewGuid();

        var numbers = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => NextNumberAsync(tenant)));

        numbers.Select(n => n.Value).Should().OnlyHaveUniqueItems().And.HaveCount(20);
    }

    [Fact]
    public async Task Events_land_in_the_outbox_as_versioned_envelopes_without_personal_data()
    {
        var customer = await SeedIndividualAsync(first: "Marie", last: "Curie");

        await using var db = fixture.CreateContext(_tenant);
        var messages = (await db.OutboxMessages.AsNoTracking().ToListAsync())
            .Where(m => m.Payload.Contains(customer.Id.Value.ToString()))
            .ToList();

        messages.Select(m => m.Type).Should().Contain(["CustomerRegistered", "CustomerContactUpdated", "CustomerAddressUpdated", "CustomerActivated"]);

        var registered = JsonDocument.Parse(messages.Single(m => m.Type == "CustomerRegistered").Payload).RootElement;
        registered.GetProperty("eventType").GetString().Should().Be("CustomerRegistered");
        registered.GetProperty("schemaVersion").GetInt32().Should().Be(1);
        registered.GetProperty("tenantId").GetGuid().Should().Be(_tenant);
        registered.GetProperty("data").GetProperty("customerId").GetGuid().Should().Be(customer.Id.Value);
        registered.GetProperty("data").GetProperty("customerNumber").GetString().Should().Be(customer.Number.Value);
        registered.GetProperty("data").GetProperty("customerType").GetString().Should().Be("Individual");

        messages.Should().AllSatisfy(m => m.Payload.Should().NotContain("Curie").And.NotContain("Marie").And.NotContain("6561234567"));
    }

    [Fact]
    public async Task Every_change_is_audited_with_actor_reason_and_changed_fields()
    {
        var customer = await SeedIndividualAsync();
        fixture.Actor.UserId = "auditor-42";

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = (await Repo(db).GetByIdAsync(customer.Id))!;
            loaded.Deactivate("Customer asked to close the relationship", Now);
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext(_tenant);
        var records = await verify.AuditRecords.AsNoTracking().Where(a => a.CustomerId == customer.Id.Value).ToListAsync();

        records.Select(r => r.Action).Should().Contain(["CustomerRegistered", "CustomerActivated", "CustomerDeactivated"]);
        var deactivated = records.Single(r => r.Action == "CustomerDeactivated");
        deactivated.ActorId.Should().Be("auditor-42");
        deactivated.Reason.Should().Be("Customer asked to close the relationship");
        deactivated.ChangedFields.Should().Equal("status");

        await using var otherTenant = fixture.CreateContext(Guid.NewGuid());
        (await otherTenant.AuditRecords.AnyAsync(a => a.CustomerId == customer.Id.Value)).Should().BeFalse("audit is tenant-scoped");
    }

    [Fact]
    public async Task Another_tenant_cannot_see_the_customer()
    {
        var customer = await SeedIndividualAsync();

        await using var otherTenant = fixture.CreateContext(Guid.NewGuid());

        (await Repo(otherTenant).GetByIdAsync(customer.Id)).Should().BeNull();
        (await Repo(otherTenant).ExistsAsync(customer.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task Changing_only_a_child_row_bumps_the_aggregate_version()
    {
        var customer = await SeedIndividualAsync();

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = (await Repo(db).GetByIdAsync(customer.Id))!;
            loaded.UpdateContact(loaded.Contacts.Single(c => c.Type == ContactType.Phone).Id, "+6598765432", Now);
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext(_tenant);
        var reloaded = (await Repo(verify).GetByIdAsync(customer.Id))!;
        reloaded.PrimaryContact(ContactType.Phone)!.Value.Should().Be("+6598765432");
        verify.Entry(reloaded).Property<long>(CustomerDbContext.Version).CurrentValue.Should().Be(2);
    }

    [Fact]
    public async Task Concurrent_edits_of_the_same_aggregate_are_rejected()
    {
        var customer = await SeedIndividualAsync();

        await using var first = fixture.CreateContext(_tenant);
        await using var second = fixture.CreateContext(_tenant);
        var a = (await Repo(first).GetByIdAsync(customer.Id))!;
        var b = (await Repo(second).GetByIdAsync(customer.Id))!;

        a.AddAddress(AddressType.Mailing, PostalAddress.Create("PO Box 1", null, "Singapore", null, null, "SG"), false, Now);
        await first.SaveChangesAsync();

        b.Deactivate("Stale edit", Now);
        var act = () => second.SaveChangesAsync();

        await act.Should().ThrowAsync<ConcurrencyException>();
    }

    [Fact]
    public async Task The_database_rejects_a_registration_number_already_used_in_the_tenant()
    {
        await SeedCorporateAsync("201900002B");

        var act = () => SeedCorporateAsync("201900002B");
        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be(CustomerErrorCodes.RegistrationNumberTaken);

        await SeedCorporateAsync("201900002B", tenant: Guid.NewGuid()); // another tenant may
    }

    [Fact]
    public async Task The_database_rejects_an_identification_held_by_another_customer()
    {
        var holder = await SeedIndividualAsync(first: "Holder");
        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = (await Repo(db).GetByIdAsync(holder.Id))!;
            loaded.AddIdentification(IdentificationType.Passport, "E1234567", "SG", null, Now);
            await db.SaveChangesAsync();
        }

        var other = await SeedIndividualAsync(first: "Other");
        await using var second = fixture.CreateContext(_tenant);
        var otherLoaded = (await Repo(second).GetByIdAsync(other.Id))!;
        otherLoaded.AddIdentification(IdentificationType.Passport, "E1234567", "SG", null, Now);

        var act = () => second.SaveChangesAsync();
        (await act.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be(CustomerErrorCodes.IdentificationTaken);
    }

    [Fact]
    public async Task Search_specification_filters_by_child_rows_sorts_counts_and_pages_in_the_database()
    {
        await SeedIndividualAsync("Anna", "Zed");
        var bob = await SeedIndividualAsync("Bob", "Young");
        await SeedIndividualAsync("Carl", "Xu", activate: false);
        await SeedCorporateAsync("201900003C");

        await using var db = fixture.CreateContext(_tenant);
        var repo = Repo(db);

        var individuals = new CustomerSearchSpec(new CustomerSearchCriteria(Type: CustomerType.Individual), page: 1, pageSize: 2);
        (await repo.CountAsync(individuals)).Should().Be(3);
        (await repo.ListAsync(individuals)).Select(c => c.DisplayName).Should().Equal("Anna Zed", "Bob Young");

        var byEmail = new CustomerSearchSpec(new CustomerSearchCriteria(Email: bob.PrimaryContact(ContactType.Email)!.Value), 1, 10);
        (await repo.ListAsync(byEmail)).Should().ContainSingle().Which.Id.Should().Be(bob.Id);

        var byTradingName = new CustomerSearchSpec(new CustomerSearchCriteria(Name: "acme"), 1, 10);
        (await repo.ListAsync(byTradingName)).Should().ContainSingle().Which.Type.Should().Be(CustomerType.Corporate);

        var registeredOnly = new CustomerSearchSpec(new CustomerSearchCriteria(Status: CustomerStatus.Registered, Type: CustomerType.Individual), 1, 10);
        (await repo.ListAsync(registeredOnly)).Should().ContainSingle().Which.DisplayName.Should().Be("Carl Xu");
    }

    [Fact]
    public async Task Duplicate_detection_query_runs_in_the_database()
    {
        var jane = await SeedIndividualAsync("Jane", "Doe");

        await using var db = fixture.CreateContext(_tenant);
        var detector = new CustomerDuplicateDetector(Repo(db));
        var candidate = new DuplicateCandidate(
            CustomerType.Individual,
            IndividualProfile.Create(PersonName.Create("jane", null, "DOE"), new DateOnly(1990, 5, 17), Gender.Female, null, Now),
            null,
            [(ContactType.Phone, "+6561234567")],
            []);

        var matches = await detector.FindAsync(candidate, CancellationToken.None);

        matches.Should().Contain(m => m.CustomerId == jane.Id.Value)
            .Which.Reasons.Should().Contain([DuplicateReason.SameNameAndDateOfBirth, DuplicateReason.SamePhone]);
    }
}
