using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence;
using CustomerService.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Testcontainers.PostgreSql;

namespace CustomerService.IntegrationTests.Persistence;

/// <summary>
/// The CustomerDomainModel migration carries customers created under the first schema over to the new model,
/// as it will on the existing dev database.
/// </summary>
public sealed class MigrationTests : IAsyncLifetime
{
    private const string InitialMigration = "20261205192716_InitialCreate";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine").Build();
    private readonly PostgresFixture _contexts = new();
    private readonly Guid _tenant = Guid.NewGuid();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private CustomerDbContext Context(Guid tenant)
    {
        var options = new DbContextOptionsBuilder<CustomerDbContext>();
        Infrastructure.DependencyInjection.UseCustomerDatabase(options, _container.GetConnectionString());
        return new CustomerDbContext(options.Options, _contexts.Clock, new FixedTenant(tenant), _contexts.Actor);
    }

    [Fact]
    public async Task Existing_customers_become_individuals_with_numbers_profiles_and_contacts()
    {
        await using (var db = Context(_tenant))
        {
            await db.GetService<IMigrator>().MigrateAsync(InitialMigration);
        }

        var active = Guid.NewGuid();
        var deactivated = Guid.NewGuid();
        await using (var connection = new NpgsqlConnection(_container.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var insert = new NpgsqlCommand(
                $"""
                INSERT INTO customer.customers (id, tenant_id, first_name, middle_name, last_name, date_of_birth, gender, email, phone_number,
                                                status, deactivated_at, deactivation_reason, created_at, updated_at, version)
                VALUES ('{active}', '{_tenant}', 'Jane', 'Q', 'Doe', '1990-05-17', 'female', 'Jane@Example.com', '+6561234567',
                        'active', NULL, NULL, '2026-01-01T00:00:00Z', '2026-01-01T00:00:00Z', 1),
                       ('{deactivated}', '{_tenant}', 'Old', NULL, 'Timer', '1950-01-01', 'male', 'old@example.com', NULL,
                        'deactivated', '2026-02-01T00:00:00Z', 'Duplicate', '2026-01-02T00:00:00Z', '2026-02-01T00:00:00Z', 2);
                INSERT INTO customer.customer_addresses (id, customer_id, address_type, line1, city, country_code, is_primary)
                VALUES ('{Guid.NewGuid()}', '{active}', 'billing', '1 Raffles Place', 'Singapore', 'SG', TRUE);
                """,
                connection);
            await insert.ExecuteNonQueryAsync();
        }

        await using (var db = Context(_tenant))
        {
            await db.Database.MigrateAsync();
        }

        await using var verify = Context(_tenant);
        var repo = new Repository<Customer, CustomerId>(verify);

        var jane = (await repo.GetByIdAsync(new CustomerId(active)))!;
        jane.Type.Should().Be(CustomerType.Individual);
        jane.Number.Value.Should().Be("CUS-00000001");
        jane.Status.Should().Be(CustomerStatus.Active);
        jane.DisplayName.Should().Be("Jane Q Doe");
        jane.Individual!.Name.LastName.Should().Be("Doe");
        jane.Individual.Gender.Should().Be(Gender.Female);
        jane.PrimaryContact(ContactType.Email)!.Value.Should().Be("jane@example.com");
        jane.PrimaryContact(ContactType.Phone)!.Value.Should().Be("+6561234567");
        jane.Addresses.Should().ContainSingle().Which.Type.Should().Be(AddressType.Billing);

        var old = (await repo.GetByIdAsync(new CustomerId(deactivated)))!;
        old.Number.Value.Should().Be("CUS-00000002");
        old.Status.Should().Be(CustomerStatus.Inactive);
        old.DeactivationReason.Should().Be("Duplicate");
        old.Contacts.Should().ContainSingle();

        // The sequence continues after the backfilled numbers.
        var next = await new Infrastructure.Persistence.Numbering.CustomerNumberGenerator(verify).NextAsync(_tenant);
        next.Value.Should().Be("CUS-00000003");
    }

    [Fact]
    public async Task The_migration_can_be_reverted_while_only_individuals_exist()
    {
        await using var db = Context(_tenant);
        await db.Database.MigrateAsync();

        await db.GetService<IMigrator>().MigrateAsync(InitialMigration);

        (await db.Database.GetAppliedMigrationsAsync()).Should().Equal(InitialMigration);
    }

    private sealed class FixedTenant(Guid tenantId) : Application.Common.Interfaces.ITenantContext
    {
        public Guid? TenantId => tenantId;
    }
}
