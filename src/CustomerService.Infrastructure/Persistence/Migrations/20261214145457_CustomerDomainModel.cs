using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerService.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Customer domain model P0: individual/corporate profiles, customer numbers, Registered/Active/Inactive
    /// lifecycle, contacts, identifications, audit trail.
    /// Hand-written around the generated schema so existing customers are carried over:
    /// every existing customer becomes an INDIVIDUAL with its name, birth date and gender in individual_profiles,
    /// its email and phone as primary contacts, a customer number in creation order per tenant, and
    /// status active → active, deactivated → inactive.
    /// </summary>
    public partial class CustomerDomainModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Old CHECK constraints go first: the status values change below.
            migrationBuilder.DropCheckConstraint(name: "ck_customers_status", schema: "customer", table: "customers");
            migrationBuilder.DropCheckConstraint(name: "ck_customers_gender", schema: "customer", table: "customers");
            migrationBuilder.DropCheckConstraint(name: "ck_customer_addresses_address_type", schema: "customer", table: "customer_addresses");

            // 2. New tables.
            migrationBuilder.CreateTable(
                name: "audit_records",
                schema: "customer",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    actor_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    changed_fields = table.Column<string[]>(type: "text[]", nullable: false),
                    details = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_audit_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "corporate_profiles",
                schema: "customer",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    legal_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    trading_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    registration_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    registration_country = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    tax_identification_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    incorporation_date = table.Column<DateOnly>(type: "date", nullable: true),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_corporate_profiles", x => x.customer_id);
                    table.ForeignKey(
                        name: "fk_corporate_profiles_customers_id",
                        column: x => x.customer_id,
                        principalSchema: "customer",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "customer_contacts",
                schema: "customer",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    value = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    is_primary = table.Column<bool>(type: "boolean", nullable: false),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customer_contacts", x => x.id);
                    table.CheckConstraint("ck_customer_contacts_contact_type", "contact_type IN ('email', 'phone')");
                    table.ForeignKey(
                        name: "fk_customer_contacts_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "customer",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "customer_identifications",
                schema: "customer",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    identification_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    issuing_country = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: false),
                    expiry_date = table.Column<DateOnly>(type: "date", nullable: true),
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customer_identifications", x => x.id);
                    table.CheckConstraint("ck_customer_identifications_identification_type", "identification_type IN ('national_id', 'passport', 'driving_licence', 'residence_permit', 'other')");
                    table.ForeignKey(
                        name: "fk_customer_identifications_customers_customer_id",
                        column: x => x.customer_id,
                        principalSchema: "customer",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "customer_number_sequences",
                schema: "customer",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    last_value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_customer_number_sequences", x => x.tenant_id);
                });

            migrationBuilder.CreateTable(
                name: "individual_profiles",
                schema: "customer",
                columns: table => new
                {
                    customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                    first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    middle_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                    gender = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nationality = table.Column<string>(type: "character(2)", fixedLength: true, maxLength: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_individual_profiles", x => x.customer_id);
                    table.CheckConstraint("ck_individual_profiles_gender", "gender IN ('unspecified', 'male', 'female', 'other')");
                    table.ForeignKey(
                        name: "fk_individual_profiles_customers_id",
                        column: x => x.customer_id,
                        principalSchema: "customer",
                        principalTable: "customers",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 3. New customer columns. customer_number and display_name are filled before they become NOT NULL.
            migrationBuilder.AddColumn<string>(
                name: "customer_type",
                schema: "customer",
                table: "customers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "individual");

            migrationBuilder.AddColumn<string>(
                name: "customer_number",
                schema: "customer",
                table: "customers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "display_name",
                schema: "customer",
                table: "customers",
                type: "character varying(302)",
                maxLength: 302,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "activated_at",
                schema: "customer",
                table: "customers",
                type: "timestamp with time zone",
                nullable: true);

            // 4. Carry existing customers over.
            migrationBuilder.Sql("""
                UPDATE customer.customers AS c
                SET customer_number = 'CUS-' || lpad(n.seq::text, 8, '0'),
                    display_name = concat_ws(' ', c.first_name, c.middle_name, c.last_name),
                    activated_at = c.created_at,
                    status = CASE c.status WHEN 'deactivated' THEN 'inactive' ELSE c.status END
                FROM (
                    SELECT id, row_number() OVER (PARTITION BY tenant_id ORDER BY created_at, id) AS seq
                    FROM customer.customers
                ) AS n
                WHERE n.id = c.id;

                INSERT INTO customer.customer_number_sequences (tenant_id, last_value)
                SELECT tenant_id, count(*) FROM customer.customers GROUP BY tenant_id;

                INSERT INTO customer.individual_profiles (customer_id, first_name, middle_name, last_name, date_of_birth, gender, nationality)
                SELECT id, first_name, middle_name, last_name, date_of_birth, gender, NULL FROM customer.customers;

                INSERT INTO customer.customer_contacts (id, customer_id, contact_type, value, is_primary)
                SELECT gen_random_uuid(), id, 'email', lower(email::text), TRUE FROM customer.customers;

                INSERT INTO customer.customer_contacts (id, customer_id, contact_type, value, is_primary)
                SELECT gen_random_uuid(), id, 'phone', phone_number, TRUE FROM customer.customers WHERE phone_number IS NOT NULL;

                ALTER TABLE customer.customers ALTER COLUMN customer_type DROP DEFAULT;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "customer_number",
                schema: "customer",
                table: "customers",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "display_name",
                schema: "customer",
                table: "customers",
                type: "character varying(302)",
                maxLength: 302,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(302)",
                oldMaxLength: 302,
                oldNullable: true);

            // 5. Columns that moved to individual_profiles and customer_contacts.
            migrationBuilder.DropIndex(name: "ix_customers_tenant_id_email", schema: "customer", table: "customers");
            migrationBuilder.Sql("DROP INDEX IF EXISTS customer.ix_customers_tenant_id_name;");
            migrationBuilder.DropColumn(name: "first_name", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "middle_name", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "last_name", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "date_of_birth", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "gender", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "email", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "phone_number", schema: "customer", table: "customers");

            // citext was only used by customers.email.
            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:citext", ",,");

            // 6. Indexes and CHECK constraints of the new model.
            migrationBuilder.CreateIndex(
                name: "ix_customers_tenant_id_display_name",
                schema: "customer",
                table: "customers",
                columns: new[] { "tenant_id", "display_name" });

            migrationBuilder.CreateIndex(
                name: "ux_customers_tenant_id_customer_number",
                schema: "customer",
                table: "customers",
                columns: new[] { "tenant_id", "customer_number" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_customer_type",
                schema: "customer",
                table: "customers",
                sql: "customer_type IN ('individual', 'corporate')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customers_status",
                schema: "customer",
                table: "customers",
                sql: "status IN ('registered', 'active', 'inactive')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_customer_addresses_address_type",
                schema: "customer",
                table: "customer_addresses",
                sql: "address_type IN ('residential', 'mailing', 'registered', 'billing', 'work', 'other')");

            migrationBuilder.CreateIndex(
                name: "ix_audit_records_tenant_id_customer_id_occurred_at",
                schema: "customer",
                table: "audit_records",
                columns: new[] { "tenant_id", "customer_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ux_corporate_profiles_tenant_id_registration",
                schema: "customer",
                table: "corporate_profiles",
                columns: new[] { "tenant_id", "registration_country", "registration_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_customer_contacts_customer_id",
                schema: "customer",
                table: "customer_contacts",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ix_customer_contacts_value_contact_type",
                schema: "customer",
                table: "customer_contacts",
                columns: new[] { "value", "contact_type" });

            migrationBuilder.CreateIndex(
                name: "ix_customer_identifications_customer_id",
                schema: "customer",
                table: "customer_identifications",
                column: "customer_id");

            migrationBuilder.CreateIndex(
                name: "ux_customer_identifications_tenant_id_document",
                schema: "customer",
                table: "customer_identifications",
                columns: new[] { "tenant_id", "identification_type", "issuing_country", "number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Corporate customers, extra contacts and identifications have no place in the old model.
            migrationBuilder.Sql("""
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM customer.customers WHERE customer_type = 'corporate') THEN
                        RAISE EXCEPTION 'Cannot revert CustomerDomainModel: corporate customers exist.';
                    END IF;
                END $$;
                """);

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.DropCheckConstraint(name: "ck_customers_customer_type", schema: "customer", table: "customers");
            migrationBuilder.DropCheckConstraint(name: "ck_customers_status", schema: "customer", table: "customers");
            migrationBuilder.DropCheckConstraint(name: "ck_customer_addresses_address_type", schema: "customer", table: "customer_addresses");

            migrationBuilder.AddColumn<string>(name: "first_name", schema: "customer", table: "customers", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "middle_name", schema: "customer", table: "customers", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<string>(name: "last_name", schema: "customer", table: "customers", type: "character varying(100)", maxLength: 100, nullable: true);
            migrationBuilder.AddColumn<DateOnly>(name: "date_of_birth", schema: "customer", table: "customers", type: "date", nullable: true);
            migrationBuilder.AddColumn<string>(name: "gender", schema: "customer", table: "customers", type: "character varying(20)", maxLength: 20, nullable: true);
            migrationBuilder.AddColumn<string>(name: "email", schema: "customer", table: "customers", type: "citext", maxLength: 254, nullable: true);
            migrationBuilder.AddColumn<string>(name: "phone_number", schema: "customer", table: "customers", type: "character varying(16)", maxLength: 16, nullable: true);

            migrationBuilder.Sql("""
                UPDATE customer.customers AS c
                SET first_name = p.first_name, middle_name = p.middle_name, last_name = p.last_name,
                    date_of_birth = p.date_of_birth, gender = p.gender,
                    status = CASE c.status WHEN 'active' THEN 'active' ELSE 'deactivated' END
                FROM customer.individual_profiles AS p
                WHERE p.customer_id = c.id;

                UPDATE customer.customers AS c
                SET email = coalesce(
                    (SELECT value FROM customer.customer_contacts WHERE customer_id = c.id AND contact_type = 'email' ORDER BY is_primary DESC LIMIT 1),
                    c.id::text || '@unknown.invalid');

                UPDATE customer.customers AS c
                SET phone_number = (SELECT value FROM customer.customer_contacts WHERE customer_id = c.id AND contact_type = 'phone' ORDER BY is_primary DESC LIMIT 1);

                UPDATE customer.customer_addresses SET address_type = 'mailing' WHERE address_type IN ('registered', 'other');
                """);

            migrationBuilder.AlterColumn<string>(name: "first_name", schema: "customer", table: "customers", type: "character varying(100)", maxLength: 100, nullable: false, oldClrType: typeof(string), oldType: "character varying(100)", oldMaxLength: 100, oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "last_name", schema: "customer", table: "customers", type: "character varying(100)", maxLength: 100, nullable: false, oldClrType: typeof(string), oldType: "character varying(100)", oldMaxLength: 100, oldNullable: true);
            migrationBuilder.AlterColumn<DateOnly>(name: "date_of_birth", schema: "customer", table: "customers", type: "date", nullable: false, oldClrType: typeof(DateOnly), oldType: "date", oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "gender", schema: "customer", table: "customers", type: "character varying(20)", maxLength: 20, nullable: false, oldClrType: typeof(string), oldType: "character varying(20)", oldMaxLength: 20, oldNullable: true);
            migrationBuilder.AlterColumn<string>(name: "email", schema: "customer", table: "customers", type: "citext", maxLength: 254, nullable: false, oldClrType: typeof(string), oldType: "citext", oldMaxLength: 254, oldNullable: true);

            migrationBuilder.DropTable(name: "audit_records", schema: "customer");
            migrationBuilder.DropTable(name: "corporate_profiles", schema: "customer");
            migrationBuilder.DropTable(name: "customer_contacts", schema: "customer");
            migrationBuilder.DropTable(name: "customer_identifications", schema: "customer");
            migrationBuilder.DropTable(name: "customer_number_sequences", schema: "customer");
            migrationBuilder.DropTable(name: "individual_profiles", schema: "customer");

            migrationBuilder.DropIndex(name: "ix_customers_tenant_id_display_name", schema: "customer", table: "customers");
            migrationBuilder.DropIndex(name: "ux_customers_tenant_id_customer_number", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "activated_at", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "customer_number", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "display_name", schema: "customer", table: "customers");
            migrationBuilder.DropColumn(name: "customer_type", schema: "customer", table: "customers");

            migrationBuilder.CreateIndex(name: "ix_customers_tenant_id_email", schema: "customer", table: "customers", columns: new[] { "tenant_id", "email" }, unique: true);
            migrationBuilder.Sql("CREATE INDEX ix_customers_tenant_id_name ON customer.customers (tenant_id, last_name, first_name);");
            migrationBuilder.AddCheckConstraint(name: "ck_customers_gender", schema: "customer", table: "customers", sql: "gender IN ('unspecified', 'male', 'female', 'other')");
            migrationBuilder.AddCheckConstraint(name: "ck_customers_status", schema: "customer", table: "customers", sql: "status IN ('active', 'deactivated')");
            migrationBuilder.AddCheckConstraint(name: "ck_customer_addresses_address_type", schema: "customer", table: "customer_addresses", sql: "address_type IN ('residential', 'mailing', 'billing', 'work')");
        }
    }
}
