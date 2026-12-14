using CustomerService.Application.Common.Exceptions;
using CustomerService.Application.Common.Interfaces;
using CustomerService.Application.Features.Customers.Common;
using CustomerService.Domain.Common;
using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence.Audit;
using CustomerService.Infrastructure.Persistence.Converters;
using CustomerService.Infrastructure.Persistence.Numbering;
using CustomerService.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Npgsql;

namespace CustomerService.Infrastructure.Persistence;

public sealed class CustomerDbContext(
    DbContextOptions<CustomerDbContext> options,
    IDateTimeProvider dateTimeProvider,
    ITenantContext tenantContext,
    ICurrentUser currentUser)
    : DbContext(options), IUnitOfWork
{
    public const string Schema = "customer";

    // Shadow properties added to every aggregate root: kept out of the domain model.
    public const string CreatedAt = nameof(CreatedAt);
    public const string UpdatedAt = nameof(UpdatedAt);
    public const string Version = nameof(Version);

    /// <summary>Shadow property on child tables that carries the owning customer's tenant, for tenant-scoped unique indexes.</summary>
    public const string TenantId = nameof(TenantId);

    internal const string CustomerNumberIndex = "ux_customers_tenant_id_customer_number";
    internal const string RegistrationNumberIndex = "ux_corporate_profiles_tenant_id_registration";
    internal const string IdentificationIndex = "ux_customer_identifications_tenant_id_document";

    /// <summary>Unique indexes that back business rules, and the conflict each violation means.</summary>
    private static readonly Dictionary<string, (string Code, string Message)> UniqueRules = new()
    {
        [CustomerNumberIndex] = (CustomerErrorCodes.NumberTaken, "The customer number is already used. Retry the request."),
        [RegistrationNumberIndex] = (CustomerErrorCodes.RegistrationNumberTaken, "Another customer already has this registration number."),
        [IdentificationIndex] = (CustomerErrorCodes.IdentificationTaken, "This identification already belongs to another customer."),
    };

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<AuditRecord> AuditRecords => Set<AuditRecord>();

    public DbSet<CustomerNumberSequence> CustomerNumberSequences => Set<CustomerNumberSequence>();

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
        CopyTenantToChildren();
        MoveDomainEventsToOutboxAndAudit();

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
                                               ConstraintName: { } constraint,
                                           }
                                           && UniqueRules.ContainsKey(constraint))
        {
            // Two requests claimed the same number or document at once; the application-level check saw neither.
            var rule = UniqueRules[((PostgresException)ex.InnerException).ConstraintName!];
            throw new ConflictException(rule.Code, rule.Message, ex);
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<CustomerId>().HaveConversion<CustomerIdConverter>();
        configurationBuilder.Properties<AddressId>().HaveConversion<AddressIdConverter>();
        configurationBuilder.Properties<ContactId>().HaveConversion<ContactIdConverter>();
        configurationBuilder.Properties<IdentificationId>().HaveConversion<IdentificationIdConverter>();
        configurationBuilder.Properties<CustomerNumber>().HaveConversion<CustomerNumberConverter>();

        configurationBuilder.Properties<CustomerType>().HaveConversion<SnakeCaseEnumConverter<CustomerType>>().HaveMaxLength(20);
        configurationBuilder.Properties<CustomerStatus>().HaveConversion<SnakeCaseEnumConverter<CustomerStatus>>().HaveMaxLength(20);
        configurationBuilder.Properties<Gender>().HaveConversion<SnakeCaseEnumConverter<Gender>>().HaveMaxLength(20);
        configurationBuilder.Properties<AddressType>().HaveConversion<SnakeCaseEnumConverter<AddressType>>().HaveMaxLength(20);
        configurationBuilder.Properties<ContactType>().HaveConversion<SnakeCaseEnumConverter<ContactType>>().HaveMaxLength(20);
        configurationBuilder.Properties<IdentificationType>().HaveConversion<SnakeCaseEnumConverter<IdentificationType>>().HaveMaxLength(30);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CustomerDbContext).Assembly);

        modelBuilder.Entity<Customer>().HasQueryFilter(c => c.TenantId == CurrentTenantId);
        modelBuilder.Entity<AuditRecord>().HasQueryFilter(a => a.TenantId == CurrentTenantId);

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

    /// <summary>Fills the tenant shadow property of new or changed child rows from their customer.</summary>
    private void CopyTenantToChildren()
    {
        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified)
                || entry.Entity is IAggregateRoot
                || entry.Metadata.FindProperty(TenantId) is not { } tenantProperty
                || !tenantProperty.IsShadowProperty())
            {
                continue;
            }

            if (FindAggregateRoot(entry) is Customer customer)
            {
                entry.Property(TenantId).CurrentValue = customer.TenantId;
            }
        }
    }

    /// <summary>
    /// Transactional outbox and audit trail: every domain event becomes an outbox message (the published
    /// envelope) and an audit record, saved in the same transaction as the state change that raised it.
    /// </summary>
    private void MoveDomainEventsToOutboxAndAudit()
    {
        var aggregates = ChangeTracker.Entries<IAggregateRoot>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var customerEvent = domainEvent as CustomerDomainEvent;

                OutboxMessages.Add(new OutboxMessage
                {
                    Id = domainEvent.EventId,
                    Type = EventEnvelope.EventType(domainEvent),
                    Payload = EventEnvelope.Serialize(domainEvent, customerEvent?.TenantId),
                    OccurredAt = domainEvent.OccurredOnUtc,
                });

                if (customerEvent is not null)
                {
                    AuditRecords.Add(new AuditRecord
                    {
                        Id = customerEvent.EventId,
                        TenantId = customerEvent.TenantId,
                        CustomerId = customerEvent.CustomerId.Value,
                        Action = EventEnvelope.EventType(customerEvent),
                        ActorId = currentUser.UserId,
                        Reason = customerEvent.Reason,
                        ChangedFields = ChangedFields(customerEvent),
                        Details = EventEnvelope.Data(customerEvent).ToJsonString(EventEnvelope.JsonOptions),
                        OccurredAt = customerEvent.OccurredOnUtc,
                    });
                }
            }

            aggregate.ClearDomainEvents();
        }
    }

    private static string[] ChangedFields(CustomerDomainEvent domainEvent) => domainEvent switch
    {
        CustomerProfileUpdatedDomainEvent e => e.ChangedFields.ToArray(),
        CustomerContactUpdatedDomainEvent => ["contacts"],
        CustomerAddressUpdatedDomainEvent => ["addresses"],
        CustomerIdentificationUpdatedDomainEvent => ["identifications"],
        CustomerActivatedDomainEvent or CustomerDeactivatedDomainEvent => ["status"],
        _ => [],
    };
}
