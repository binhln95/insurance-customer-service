using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerService.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", t =>
        {
            t.HasCheckConstraint("ck_customers_status", EnumCheck.In<CustomerStatus>("status"));
            t.HasCheckConstraint("ck_customers_gender", EnumCheck.In<Gender>("gender"));
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.TenantId);
        builder.Property(c => c.DateOfBirth);
        builder.Property(c => c.Email).HasMaxLength(Email.MaxLength);
        builder.Property(c => c.DeactivationReason).HasMaxLength(Customer.DeactivationReasonMaxLength);

        // Email is unique per tenant. citext makes the comparison case-insensitive.
        builder.HasIndex(c => new { c.TenantId, c.Email })
            .IsUnique()
            .HasDatabaseName(CustomerDbContext.CustomerEmailIndex);

        // PersonName is a value object stored in the customers row (table splitting).
        builder.OwnsOne(c => c.Name, name =>
        {
            name.Property(n => n.FirstName).HasColumnName("first_name").HasMaxLength(PersonName.PartMaxLength);
            name.Property(n => n.MiddleName).HasColumnName("middle_name").HasMaxLength(PersonName.PartMaxLength);
            name.Property(n => n.LastName).HasColumnName("last_name").HasMaxLength(PersonName.PartMaxLength);
            name.Ignore(n => n.FullName);
        });
        builder.Navigation(c => c.Name).IsRequired();

        // ix_customers_tenant_id_name (tenant_id, last_name, first_name) backs the customer search sort.
        // EF Core cannot index across an owner and its owned type, so the migration creates it with raw SQL.

        // Addresses are child entities of the aggregate, in their own table. Being owned,
        // they are always loaded and saved with the customer, so the generic repository needs no Include.
        builder.OwnsMany(c => c.Addresses, address =>
        {
            address.ToTable("customer_addresses", t =>
                t.HasCheckConstraint("ck_customer_addresses_address_type", EnumCheck.In<AddressType>("address_type")));

            address.WithOwner().HasForeignKey("CustomerId");
            address.HasKey(a => a.Id);
            address.Property(a => a.Id).ValueGeneratedNever();
            address.Property(a => a.Type).HasColumnName("address_type");
            address.HasIndex("CustomerId");

            address.OwnsOne(a => a.Address, postal =>
            {
                postal.Property(p => p.Line1).HasColumnName("line1").HasMaxLength(PostalAddress.LineMaxLength);
                postal.Property(p => p.Line2).HasColumnName("line2").HasMaxLength(PostalAddress.LineMaxLength);
                postal.Property(p => p.City).HasColumnName("city").HasMaxLength(PostalAddress.CityMaxLength);
                postal.Property(p => p.Region).HasColumnName("region").HasMaxLength(PostalAddress.RegionMaxLength);
                postal.Property(p => p.PostalCode).HasColumnName("postal_code").HasMaxLength(PostalAddress.PostalCodeMaxLength);
                postal.Property(p => p.CountryCode).HasColumnName("country_code").HasMaxLength(2).IsFixedLength();
            });
            address.Navigation(a => a.Address).IsRequired();
        });
        builder.Navigation(c => c.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(c => c.PrimaryAddress);
        builder.Ignore(c => c.IsActive);
    }
}
