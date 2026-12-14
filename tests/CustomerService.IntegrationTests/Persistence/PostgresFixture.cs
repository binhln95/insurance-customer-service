using CustomerService.Application.Common.Interfaces;
using CustomerService.Infrastructure;
using CustomerService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace CustomerService.IntegrationTests.Persistence;

/// <summary>Starts a throwaway Postgres container (requires Docker) and applies the real migrations once.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:16-alpine").Build();

    public MutableClock Clock { get; } = new();

    /// <summary>The user recorded as the actor in audit records.</summary>
    public TestUser Actor { get; } = new();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>A context that sees only <paramref name="tenantId"/>'s customers, as an API request for that tenant would.</summary>
    public CustomerDbContext CreateContext(Guid tenantId)
    {
        var options = new DbContextOptionsBuilder<CustomerDbContext>();
        options.UseCustomerDatabase(_container.GetConnectionString());

        return new CustomerDbContext(options.Options, Clock, new FixedTenant(tenantId), Actor);
    }

    public async Task InitializeAsync()
    {
        await _container.StartAsync();
        await using var db = CreateContext(Guid.Empty);
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    private sealed class FixedTenant(Guid tenantId) : ITenantContext
    {
        public Guid? TenantId => tenantId;
    }
}

public sealed class TestUser : ICurrentUser
{
    public string? UserId { get; set; } = "user-under-test";

    public bool HasPermission(string permission) => true;
}

public sealed class MutableClock : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}
