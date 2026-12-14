using CustomerService.Domain.Customers;
using CustomerService.Infrastructure.Persistence.Converters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CustomerService.Infrastructure.Persistence.Configurations;

/// <summary>
/// The customer aggregate: the <c>customers</c> row plus one table per child type. All children are owned,
/// so they are always loaded and saved with the customer (the generic repository needs no Include).
/// </summary>
internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", t =>
        {
            t.HasCheckConstraint("ck_customers_status", EnumCheck.In<CustomerStatus>("status"));
            t.HasCheckConstraint("ck_customers_customer_type", EnumCheck.In<CustomerType>("customer_type"));
        });

        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();

        builder.Property(c => c.TenantId);
        builder.Property(c => c.Number).HasColumnName("customer_number").HasMaxLength(CustomerNumber.MaxLength);
        builder.Property(c => c.Type).HasColumnName("customer_type");
        builder.Property(c => c.DisplayName).HasMaxLength(Customer.DisplayNameMaxLength);
        builder.Property(c => c.DeactivationReason).HasMaxLength(Customer.ReasonMaxLength);

        builder.HasIndex(c => new { c.TenantId, c.Number })
            .IsUnique()
            .HasDatabaseName(CustomerDbContext.CustomerNumberIndex);

        // Backs the default sort (display name) and name search within a tenant.
        builder.HasIndex(c => new { c.TenantId, c.DisplayName })
            .HasDatabaseName("ix_customers_tenant_id_display_name");

        ConfigureIndividualProfile(builder);
        ConfigureCorporateProfile(builder);
        ConfigureContacts(builder);
        ConfigureAddresses(builder);
        ConfigureIdentifications(builder);

        builder.Ignore(c => c.PrimaryAddress);
        builder.Ignore(c => c.IsActive);
    }

    /// <summary>Individual profile: its own table, one row per individual customer.</summary>
    private static void ConfigureIndividualProfile(EntityTypeBuilder<Customer> builder)
    {
        builder.OwnsOne(c => c.Individual, profile =>
        {
            profile.ToTable("individual_profiles", t =>
                t.HasCheckConstraint("ck_individual_profiles_gender", EnumCheck.In<Gender>("gender")));
            profile.WithOwner().HasForeignKey("CustomerId");
            profile.HasKey("CustomerId");
            profile.Property("CustomerId").HasColumnName("customer_id");

            profile.Property(p => p.Nationality).HasMaxLength(2).IsFixedLength();

            profile.OwnsOne(p => p.Name, name =>
            {
                name.Property(n => n.FirstName).HasColumnName("first_name").HasMaxLength(PersonName.PartMaxLength);
                name.Property(n => n.MiddleName).HasColumnName("middle_name").HasMaxLength(PersonName.PartMaxLength);
                name.Property(n => n.LastName).HasColumnName("last_name").HasMaxLength(PersonName.PartMaxLength);
                name.Ignore(n => n.FullName);
            });
            profile.Navigation(p => p.Name).IsRequired();
        });
    }

    /// <summary>
    /// Corporate profile: its own table, one row per corporate customer. Carries a copy of the tenant id so the
    /// database can enforce one registration number per country within a tenant.
    /// </summary>
    private static void ConfigureCorporateProfile(EntityTypeBuilder<Customer> builder)
    {
        builder.OwnsOne(c => c.Corporate, profile =>
        {
            profile.ToTable("corporate_profiles");
            profile.WithOwner().HasForeignKey("CustomerId");
            profile.HasKey("CustomerId");
            profile.Property("CustomerId").HasColumnName("customer_id");
            profile.Property<Guid>(CustomerDbContext.TenantId);

            profile.Property(p => p.LegalName).HasMaxLength(CorporateProfile.NameMaxLength);
            profile.Property(p => p.TradingName).HasMaxLength(CorporateProfile.NameMaxLength);
            profile.Property(p => p.RegistrationNumber).HasMaxLength(CorporateProfile.RegistrationNumberMaxLength);
            profile.Property(p => p.RegistrationCountry).HasMaxLength(2).IsFixedLength();
            profile.Property(p => p.TaxIdentificationNumber).HasMaxLength(CorporateProfile.TaxIdentificationNumberMaxLength);
            profile.Property(p => p.IncorporationDate);

            profile.HasIndex(CustomerDbContext.TenantId, nameof(CorporateProfile.RegistrationCountry), nameof(CorporateProfile.RegistrationNumber))
                .IsUnique()
                .HasDatabaseName(CustomerDbContext.RegistrationNumberIndex);
        });
    }

    private static void ConfigureContacts(EntityTypeBuilder<Customer> builder)
    {
        builder.OwnsMany(c => c.Contacts, contact =>
        {
            contact.ToTable("customer_contacts", t =>
                t.HasCheckConstraint("ck_customer_contacts_contact_type", EnumCheck.In<ContactType>("contact_type")));
            contact.WithOwner().HasForeignKey("CustomerId");
            contact.HasKey(c => c.Id);
            contact.Property(c => c.Id).ValueGeneratedNever();
            contact.Property(c => c.Type).HasColumnName("contact_type");
            contact.Property(c => c.Value).HasMaxLength(Email.MaxLength);

            contact.HasIndex("CustomerId");
            // Search and duplicate detection look contacts up by exact value.
            contact.HasIndex(c => new { c.Value, c.Type }).HasDatabaseName("ix_customer_contacts_value_contact_type");
        });
        builder.Navigation(c => c.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureAddresses(EntityTypeBuilder<Customer> builder)
    {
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
    }

    /// <summary>
    /// Identification records. Carry a copy of the tenant id so the database can enforce that one identity
    /// document (type, issuing country, number) belongs to one customer of a tenant.
    /// </summary>
    private static void ConfigureIdentifications(EntityTypeBuilder<Customer> builder)
    {
        builder.OwnsMany(c => c.Identifications, identification =>
        {
            identification.ToTable("customer_identifications", t =>
                t.HasCheckConstraint("ck_customer_identifications_identification_type", EnumCheck.In<IdentificationType>("identification_type")));
            identification.WithOwner().HasForeignKey("CustomerId");
            identification.HasKey(i => i.Id);
            identification.Property(i => i.Id).ValueGeneratedNever();
            identification.Property<Guid>(CustomerDbContext.TenantId);
            identification.Property(i => i.Type).HasColumnName("identification_type");
            identification.Property(i => i.Number).HasMaxLength(CustomerIdentification.NumberMaxLength);
            identification.Property(i => i.IssuingCountry).HasMaxLength(2).IsFixedLength();
            identification.Ignore(i => i.MaskedNumber);

            identification.HasIndex("CustomerId");
            identification.HasIndex(
                    CustomerDbContext.TenantId,
                    nameof(CustomerIdentification.Type),
                    nameof(CustomerIdentification.IssuingCountry),
                    nameof(CustomerIdentification.Number))
                .IsUnique()
                .HasDatabaseName(CustomerDbContext.IdentificationIndex);
        });
        builder.Navigation(c => c.Identifications).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
