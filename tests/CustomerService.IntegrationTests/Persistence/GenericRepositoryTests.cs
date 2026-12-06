using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Features.Customers.Specifications;
using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence;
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

    private async Task<Customer> SeedAsync(string first = "Jane", string last = "Doe", string? email = null, Guid? tenant = null)
    {
        await using var db = fixture.CreateContext(tenant ?? _tenant);
        var customer = Customer.Register(
            tenant ?? _tenant,
            PersonName.Create(first, null, last),
            new DateOnly(1990, 5, 17),
            Gender.Female,
            Email.Create(email ?? $"{first}.{last}.{Guid.NewGuid():N}@example.com"),
            PhoneNumber.Create("+6561234567"),
            Now);
        customer.AddAddress(AddressType.Residential, PostalAddress.Create("1 Raffles Place", null, "Singapore", null, "048616", "SG"), false, Now);

        Repo(db).Add(customer);
        await db.SaveChangesAsync();
        return customer;
    }

    [Fact]
    public async Task Aggregate_round_trips_with_owned_children_and_events_land_in_the_outbox()
    {
        var customer = await SeedAsync();

        await using var db = fixture.CreateContext(_tenant);
        var loaded = await Repo(db).GetByIdAsync(customer.Id);

        loaded.Should().NotBeNull();
        loaded!.Name.Should().Be(customer.Name);
        loaded.Email.Should().Be(customer.Email);
        loaded.PhoneNumber.Should().Be(customer.PhoneNumber);
        loaded.Addresses.Should().ContainSingle().Which.Address.CountryCode.Should().Be("SG");
        loaded.PrimaryAddress.Should().NotBeNull();
        db.Entry(loaded).Property<long>(CustomerDbContext.Version).CurrentValue.Should().Be(1);

        // payload is jsonb, which has no LIKE: filter in memory.
        var messages = await db.OutboxMessages.AsNoTracking().ToListAsync();
        var eventTypes = messages
            .Where(m => m.Payload.Contains(customer.Id.Value.ToString()))
            .Select(m => m.Type)
            .ToList();
        eventTypes.Should().Contain(t => t.EndsWith(nameof(CustomerRegisteredDomainEvent)))
            .And.Contain(t => t.EndsWith(nameof(CustomerAddressAddedDomainEvent)));
    }

    [Fact]
    public async Task Another_tenant_cannot_see_the_customer()
    {
        var customer = await SeedAsync();

        await using var db = fixture.CreateContext(Guid.NewGuid());
        var repo = Repo(db);

        (await repo.GetByIdAsync(customer.Id)).Should().BeNull();
        (await repo.ExistsAsync(customer.Id)).Should().BeFalse();
        (await repo.AnyAsync(new CustomerByEmailSpec(customer.Email))).Should().BeFalse();
    }

    [Fact]
    public async Task Changing_only_a_child_row_bumps_the_aggregate_version()
    {
        var customer = await SeedAsync();

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = await Repo(db).GetByIdAsync(customer.Id);
            loaded!.UpdateAddress(
                loaded.Addresses[0].Id,
                AddressType.Mailing,
                PostalAddress.Create("2 Orchard Road", "#10-01", "Singapore", null, "238801", "SG"),
                Now);
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext(_tenant);
        var reloaded = await Repo(verify).GetByIdAsync(customer.Id);
        reloaded!.Addresses.Single().Address.Line1.Should().Be("2 Orchard Road");
        reloaded.Addresses.Single().Type.Should().Be(AddressType.Mailing);
        verify.Entry(reloaded).Property<long>(CustomerDbContext.Version).CurrentValue.Should().Be(2);
    }

    [Fact]
    public async Task Adding_and_removing_addresses_on_a_loaded_aggregate_is_persisted()
    {
        var customer = await SeedAsync();

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = await Repo(db).GetByIdAsync(customer.Id);
            loaded!.AddAddress(AddressType.Work, PostalAddress.Create("3 Work St", null, "Hanoi", null, null, "VN"), makePrimary: true, Now);
            loaded.RemoveAddress(loaded.Addresses[0].Id, Now);
            await db.SaveChangesAsync();
        }

        await using var verify = fixture.CreateContext(_tenant);
        var reloaded = await Repo(verify).GetByIdAsync(customer.Id);
        reloaded!.Addresses.Should().ContainSingle().Which.Should().Match<CustomerAddress>(a => a.IsPrimary && a.Address.City == "Hanoi");
    }

    [Fact]
    public async Task Concurrent_edits_of_the_same_aggregate_are_rejected()
    {
        var customer = await SeedAsync();

        await using var first = fixture.CreateContext(_tenant);
        await using var second = fixture.CreateContext(_tenant);
        var a = await Repo(first).GetByIdAsync(customer.Id);
        var b = await Repo(second).GetByIdAsync(customer.Id);

        a!.ChangeContactDetails(Email.Create($"a.{Guid.NewGuid():N}@example.com"), null, Now);
        await first.SaveChangesAsync();

        b!.ChangeContactDetails(Email.Create($"b.{Guid.NewGuid():N}@example.com"), null, Now);
        var act = () => second.SaveChangesAsync();

        await act.Should().ThrowAsync<ConcurrencyException>();
    }

    [Fact]
    public async Task Duplicate_email_in_the_same_tenant_is_a_conflict_but_allowed_in_another_tenant()
    {
        var email = $"dup.{Guid.NewGuid():N}@Example.com";
        await SeedAsync(email: email);

        var sameTenant = () => SeedAsync(email: email.ToUpperInvariant());
        (await sameTenant.Should().ThrowAsync<ConflictException>()).Which.Code.Should().Be("customer.email_taken");

        var otherTenant = () => SeedAsync(email: email, tenant: Guid.NewGuid());
        await otherTenant.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Search_specification_filters_sorts_counts_and_pages_in_the_database()
    {
        await SeedAsync("Charlie", "Nguyen");
        await SeedAsync("Alice", "Nguyen");
        await SeedAsync("Bob", "Nguyen");
        await SeedAsync("Zed", "Other");
        var inactive = await SeedAsync("Dan", "Nguyen");

        await using (var db = fixture.CreateContext(_tenant))
        {
            var loaded = await Repo(db).GetByIdAsync(inactive.Id);
            loaded!.Deactivate("Duplicate", Now);
            await db.SaveChangesAsync();
        }

        await using var read = fixture.CreateContext(_tenant);
        var repo = Repo(read);

        var page1 = new CustomerSearchSpec("nguy", null, CustomerStatus.Active, page: 1, pageSize: 2);
        (await repo.CountAsync(page1)).Should().Be(3);
        (await repo.ListAsync(page1)).Select(c => c.Name.FirstName).Should().Equal("Alice", "Bob");

        var page2 = new CustomerSearchSpec("nguy", null, CustomerStatus.Active, page: 2, pageSize: 2);
        var last = await repo.ListAsync(page2);
        last.Select(c => c.Name.FirstName).Should().Equal("Charlie");
        read.Entry(last[0]).State.Should().Be(EntityState.Detached, "search results are read-only");

        var first = await repo.FirstOrDefaultAsync(new CustomerSearchSpec(null, null, CustomerStatus.Deactivated, 1, 10));
        first!.Id.Should().Be(inactive.Id);
    }
}
