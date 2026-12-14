using CustomerService.Infrastructure.Persistence.Audit;
using CustomerService.Infrastructure.Persistence.Numbering;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerService.Infrastructure.Persistence.Configurations;

internal sealed class AuditRecordConfiguration : IEntityTypeConfiguration<AuditRecord>
{
    public void Configure(EntityTypeBuilder<AuditRecord> builder)
    {
        builder.ToTable("audit_records");

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Action).HasMaxLength(100);
        builder.Property(a => a.ActorId).HasMaxLength(100);
        builder.Property(a => a.Reason).HasMaxLength(500);
        builder.Property(a => a.Details).HasColumnType("jsonb");

        // A customer's history, newest first.
        builder.HasIndex(a => new { a.TenantId, a.CustomerId, a.OccurredAt })
            .HasDatabaseName("ix_audit_records_tenant_id_customer_id_occurred_at");
    }
}

internal sealed class CustomerNumberSequenceConfiguration : IEntityTypeConfiguration<CustomerNumberSequence>
{
    public void Configure(EntityTypeBuilder<CustomerNumberSequence> builder)
    {
        builder.ToTable("customer_number_sequences");
        builder.HasKey(s => s.TenantId);
        builder.Property(s => s.TenantId).ValueGeneratedNever();
    }
}
