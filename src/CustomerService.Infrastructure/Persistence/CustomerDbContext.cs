using System.Text.Json;
using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence.Converters;
using CustomerService.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace CustomerService.Infrastructure.Persistence;

public sealed class CustomerDbContext(
    DbContextOptions<CustomerDbContext> options,
    IDateTimeProvider dateTimeProvider,
    ITenantContext tenantContext)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "customer";

    // Shadow properties added to every aggregate root: kept out of the domain model.
    public const string CreatedAt = nameof(CreatedAt);
    public const string UpdatedAt = nameof(UpdatedAt);
    public const string Version = nameof(Version);

    internal const string CustomerEmailIndex = "ix_customers_tenant_id_email";

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    /// <summary>
    /// Read by the tenant query filter. EF Core evaluates it per query on this context instance,
    /// so each request only sees its own tenant's rows. <c>null</c> (no tenant) matches nothing.
    /// </summary>
    private Guid? CurrentTenantId => tenantContext.TenantId;

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var utcNow = dateTimeProvider.UtcNow;

        ChangeTracker.DetectChanges();
        StampChangedAggregates(utcNow);
        MoveDomainEventsToOutbox();

        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConcurrencyException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation,
                                               ConstraintName: CustomerEmailIndex,
                                           })
        {
            // Two requests registered the same email at once; the application-level check saw neither.
            throw new ConflictException(CustomerErrorCodes.EmailTaken, "Another customer already uses this email address.", ex);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<CustomerId>().HaveConversion<CustomerIdConverter>();
        configurationBuilder.Properties<AddressId>().HaveConversion<AddressIdConverter>();

        configurationBuilder.Properties<Email>().HaveConversion<EmailConverter>().HaveColumnType("citext");
        configurationBuilder.Properties<PhoneNumber>().HaveConversion<PhoneNumberConverter>().HaveMaxLength(PhoneNumber.MaxLength);

        configurationBuilder.Properties<CustomerStatus>().HaveConversion<SnakeCaseEnumConverter<CustomerStatus>>().HaveMaxLength(20);
        configurationBuilder.Properties<Gender>().HaveConversion<SnakeCaseEnumConverter<Gender>>().HaveMaxLength(20);
        configurationBuilder.Properties<AddressType>().HaveConversion<SnakeCaseEnumConverter<AddressType>>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasPostgresExtension("citext");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomerDbContext).Assembly);

        modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == CurrentTenantId);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(IAggregateRoot).IsAssignableFrom(t.ClrType))
                     .ToList())
        {
            var entity = modelBuilder.Entity(entityType.ClrType);
            entity.Ignore(nameof(IAggregateRoot.DomainEvents));
            entity.Property<DateTime>(CreatedAt);
            entity.Property<DateTime>(UpdatedAt);
            entity.Property<long>(Version).IsConcurrencyToken();
        }
    }

    /// <summary>
    /// Sets created/updated timestamps and bumps <c>version</c> for every aggregate that changed,
    /// including aggregates where only a child row changed (e.g. an address was edited).
    /// The version is the optimistic-concurrency token for the whole aggregate.
    /// </summary>
    private void StampChangedAggregates(DateTime utcNow)
    {
        var changedRoots = new HashSet<object>(ReferenceEqualityComparer.Instance);

        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            if (entry.State is EntityState.Unchanged or EntityState.Detached)
            {
                continue;
            }

            if (FindAggregateRoot(entry) is { } root)
            {
                changedRoots.Add(root);
            }
        }

        foreach (var root in changedRoots)
        {
            var entry = Entry(root);
            switch (entry.State)
            {
                case EntityState.Added:
                    entry.Property(CreatedAt).CurrentValue = utcNow;
                    entry.Property(UpdatedAt).CurrentValue = utcNow;
                    entry.Property(Version).CurrentValue = 1L;
                    break;

                case EntityState.Modified or EntityState.Unchanged:
                    entry.Property(UpdatedAt).CurrentValue = utcNow;
                    entry.Property(Version).CurrentValue = (long)entry.Property(Version).OriginalValue! + 1;
                    break;
            }
        }
    }

    /// <summary>
    /// Walks up from a changed entry to the aggregate root that owns it, through the navigations
    /// that point down to it (Customer.Addresses, then CustomerAddress.Address...).
    /// </summary>
    private object? FindAggregateRoot(EntityEntry entry)
    {
        if (entry.Entity is IAggregateRoot)
        {
            return entry.Entity;
        }

        foreach (var foreignKey in entry.Metadata.GetForeignKeys())
        {
            if (foreignKey.PrincipalToDependent is null)
            {
                continue;
            }

            var keyValues = foreignKey.Properties
                .Select(p => entry.State == EntityState.Deleted
                    ? entry.Property(p.Name).OriginalValue
                    : entry.Property(p.Name).CurrentValue)
                .ToArray();

            var owner = ChangeTracker.Entries()
                .FirstOrDefault(e => e.Metadata == foreignKey.PrincipalEntityType
                                     && foreignKey.PrincipalKey.Properties
                                         .Select(p => e.Property(p.Name).CurrentValue)
                                         .SequenceEqual(keyValues));

            if (owner is not null && FindAggregateRoot(owner) is { } root)
            {
                return root;
            }
        }

        return null;
    }

    /// <summary>Transactional outbox: events are stored in the same transaction as the state change.</summary>
    private void MoveDomainEventsToOutbox()
    {
        var aggregates = ChangeTracker.Entries<IAggregateRoot>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                OutboxMessages.Add(new OutboxMessage
                {
                    Id = domainEvent.EventId,
                    Type = domainEvent.GetType().FullName!,
                    Payload = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
                    OccurredAt = domainEvent.OccurredOnUtc,
                });
            }

            aggregate.ClearDomainEvents();
        }
    }
}
