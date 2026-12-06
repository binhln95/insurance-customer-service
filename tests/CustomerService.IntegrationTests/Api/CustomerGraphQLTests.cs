using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;

namespace CustomerService.IntegrationTests.Api;

/// <summary>End-to-end: GraphQL request -> token checked by Identity (introspection) + permission policy -> MediatR -> domain -> Postgres.</summary>
public class CustomerGraphQLTests(CustomerApiFactory factory) : IClassFixture<CustomerApiFactory>
{
    private const string CustomerFields = """
        id tenantId firstName middleName lastName fullName dateOfBirth gender email phoneNumber status deactivationReason
        addresses { id type line1 line2 city region postalCode countryCode isPrimary }
        """;

    private const string RegisterMutation = $$"""
        mutation Register($input: RegisterCustomerInput!) { registerCustomer(input: $input) { {{CustomerFields}} } }
        """;

    private const string GetQuery = $$"""
        query Get($id: UUID!) { customer(id: $id) { {{CustomerFields}} } }
        """;

    private readonly Guid _tenant = Guid.NewGuid();

    private GraphQLClient Admin => factory.GraphQL(factory.Identity.SignIn(_tenant, FakeIdentityService.AllCustomerPermissions));

    private static object RegisterInput(string? email = null, object? address = null) => new
    {
        input = new
        {
            firstName = "Jane",
            middleName = (string?)null,
            lastName = "Doe",
            dateOfBirth = "1990-05-17",
            gender = "FEMALE",
            email = email ?? $"jane.{Guid.NewGuid():N}@example.com",
            phoneNumber = "+65 6123 4567",
            address,
        },
    };

    private static readonly object SingaporeAddress = new
    {
        type = "RESIDENTIAL",
        line1 = "1 Raffles Place",
        city = "Singapore",
        postalCode = "048616",
        countryCode = "sg",
    };

    private async Task<JsonElement> RegisterAsync(string? email = null, object? address = null)
    {
        var result = await Admin.SendAsync(RegisterMutation, RegisterInput(email, address));
        result.HasErrors.Should().BeFalse(result.ToString());
        return result.Data("registerCustomer");
    }

    [Fact]
    public async Task Register_then_read_back_by_id()
    {
        var registered = await RegisterAsync(address: SingaporeAddress);

        registered.GetProperty("tenantId").GetGuid().Should().Be(_tenant);
        registered.GetProperty("fullName").GetString().Should().Be("Jane Doe");
        registered.GetProperty("phoneNumber").GetString().Should().Be("+6561234567");
        registered.GetProperty("status").GetString().Should().Be("ACTIVE");
        var address = registered.GetProperty("addresses")[0];
        address.GetProperty("countryCode").GetString().Should().Be("SG");
        address.GetProperty("isPrimary").GetBoolean().Should().BeTrue();

        var fetched = await Admin.SendAsync(GetQuery, new { id = registered.GetProperty("id").GetGuid() });

        fetched.Data("customer").GetProperty("email").GetString().Should().Be(registered.GetProperty("email").GetString());
    }

    [Fact]
    public async Task Address_lifecycle_keeps_exactly_one_primary()
    {
        var customer = await RegisterAsync(address: SingaporeAddress);
        var id = customer.GetProperty("id").GetGuid();
        var firstAddressId = customer.GetProperty("addresses")[0].GetProperty("id").GetGuid();

        var added = await Admin.SendAsync(
            """
            mutation Add($input: AddCustomerAddressInput!) {
              addCustomerAddress(input: $input) { addresses { id city isPrimary } }
            }
            """,
            new
            {
                input = new
                {
                    customerId = id,
                    makePrimary = true,
                    address = new { type = "MAILING", line1 = "5 Le Loi", city = "Ho Chi Minh City", countryCode = "VN" },
                },
            });
        added.HasErrors.Should().BeFalse(added.ToString());
        var addresses = added.Data("addCustomerAddress").GetProperty("addresses");
        addresses[0].GetProperty("city").GetString().Should().Be("Ho Chi Minh City", "the primary address is listed first");
        addresses[0].GetProperty("isPrimary").GetBoolean().Should().BeTrue();
        addresses[1].GetProperty("isPrimary").GetBoolean().Should().BeFalse();

        var removed = await Admin.SendAsync(
            """
            mutation Remove($input: RemoveCustomerAddressInput!) {
              removeCustomerAddress(input: $input) { addresses { id isPrimary } }
            }
            """,
            new { input = new { customerId = id, addressId = addresses[0].GetProperty("id").GetGuid() } });
        removed.HasErrors.Should().BeFalse(removed.ToString());
        var remaining = removed.Data("removeCustomerAddress").GetProperty("addresses");
        remaining.GetArrayLength().Should().Be(1);
        remaining[0].GetProperty("id").GetGuid().Should().Be(firstAddressId);
        remaining[0].GetProperty("isPrimary").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Search_pages_through_the_tenants_customers()
    {
        for (var i = 0; i < 3; i++)
        {
            await RegisterAsync();
        }

        var result = await Admin.SendAsync(
            """
            { customers(name: "doe", status: ACTIVE, page: 1, pageSize: 2) {
                totalCount totalPages page pageSize hasNextPage items { id lastName } } }
            """);

        result.HasErrors.Should().BeFalse(result.ToString());
        var page = result.Data("customers");
        page.GetProperty("totalCount").GetInt32().Should().Be(3);
        page.GetProperty("totalPages").GetInt32().Should().Be(2);
        page.GetProperty("hasNextPage").GetBoolean().Should().BeTrue();
        page.GetProperty("items").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task All_customers_returns_every_customer_of_the_tenant_with_full_details()
    {
        var withAddress = await RegisterAsync(address: SingaporeAddress);
        var inactiveId = (await RegisterAsync()).GetProperty("id").GetGuid();
        await Admin.SendAsync(
            """mutation($input: DeactivateCustomerInput!) { deactivateCustomer(input: $input) { id } }""",
            new { input = new { customerId = inactiveId, reason = "Duplicate record" } });
        await factory.GraphQL(factory.Identity.SignIn(Guid.NewGuid(), FakeIdentityService.AllCustomerPermissions))
            .SendAsync(RegisterMutation, RegisterInput()); // another tenant's customer must not appear

        var all = await Admin.SendAsync($$"""{ allCustomers { {{CustomerFields}} } }""");

        all.HasErrors.Should().BeFalse(all.ToString());
        var customers = all.Data("allCustomers").EnumerateArray().ToList();
        customers.Should().HaveCount(2);
        customers.Should().OnlyContain(c => c.GetProperty("tenantId").GetGuid() == _tenant);
        var full = customers.Single(c => c.GetProperty("id").GetGuid() == withAddress.GetProperty("id").GetGuid());
        full.GetProperty("addresses")[0].GetProperty("city").GetString().Should().Be("Singapore");

        var active = await Admin.SendAsync("{ allCustomers(status: ACTIVE) { id } }");
        active.Data("allCustomers").EnumerateArray().Select(c => c.GetProperty("id").GetGuid())
            .Should().Equal(withAddress.GetProperty("id").GetGuid());

        var anonymous = await factory.GraphQL().SendAsync("{ allCustomers { id } }");
        anonymous.ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
    }

    [Fact]
    public async Task Deactivated_customer_rejects_changes_with_a_domain_error()
    {
        var id = (await RegisterAsync()).GetProperty("id").GetGuid();

        var deactivated = await Admin.SendAsync(
            """mutation($input: DeactivateCustomerInput!) { deactivateCustomer(input: $input) { status deactivationReason } }""",
            new { input = new { customerId = id, reason = "Duplicate record" } });
        deactivated.Data("deactivateCustomer").GetProperty("status").GetString().Should().Be("DEACTIVATED");

        var update = await Admin.SendAsync(
            """mutation($input: UpdateCustomerContactDetailsInput!) { updateCustomerContactDetails(input: $input) { id } }""",
            new { input = new { customerId = id, email = "new@example.com" } });

        update.ErrorCode.Should().Be("DOMAIN_ERROR");
        update.Extension("reason").Should().Be("customer.deactivated");
    }

    [Fact]
    public async Task Duplicate_email_in_the_tenant_is_a_conflict()
    {
        var email = $"dup.{Guid.NewGuid():N}@example.com";
        await RegisterAsync(email);

        var second = await Admin.SendAsync(RegisterMutation, RegisterInput(email.ToUpperInvariant()));

        second.ErrorCode.Should().Be("CONFLICT");
        second.Extension("reason").Should().Be("customer.email_taken");
    }

    [Fact]
    public async Task Invalid_input_returns_every_validation_error()
    {
        var result = await Admin.SendAsync(
            RegisterMutation,
            new { input = new { firstName = "", lastName = "Doe", dateOfBirth = "1990-05-17", gender = "FEMALE", email = "nope" } });

        result.ErrorCode.Should().Be("VALIDATION_ERROR");
        result.Extension("errors").Should().Contain("FirstName").And.Contain("Email");
    }

    [Fact]
    public async Task Unknown_customer_is_null_on_query_and_not_found_on_mutation()
    {
        var unknown = Guid.NewGuid();

        var query = await Admin.SendAsync(GetQuery, new { id = unknown });
        query.HasErrors.Should().BeFalse(query.ToString());
        query.Data("customer").ValueKind.Should().Be(JsonValueKind.Null);

        var mutation = await Admin.SendAsync(
            """mutation($input: ReactivateCustomerInput!) { reactivateCustomer(input: $input) { id } }""",
            new { input = new { customerId = unknown } });
        mutation.ErrorCode.Should().Be("NOT_FOUND");
    }

    [Fact]
    public async Task Customers_are_isolated_by_tenant()
    {
        var id = (await RegisterAsync()).GetProperty("id").GetGuid();
        var otherTenant = factory.GraphQL(factory.Identity.SignIn(Guid.NewGuid(), FakeIdentityService.AllCustomerPermissions));

        var result = await otherTenant.SendAsync(GetQuery, new { id });

        result.HasErrors.Should().BeFalse(result.ToString());
        result.Data("customer").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Anonymous_callers_are_rejected()
    {
        var result = await factory.GraphQL().SendAsync("{ customers { totalCount } }");

        result.ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
    }

    [Fact]
    public async Task Callers_without_the_permission_are_rejected()
    {
        var readOnly = factory.GraphQL(factory.Identity.SignIn(_tenant, "customer:read"));

        var result = await readOnly.SendAsync(RegisterMutation, RegisterInput());

        result.ErrorCode.Should().Be("AUTH_NOT_AUTHORIZED");
    }

    [Fact]
    public async Task Every_request_is_checked_by_the_identity_service()
    {
        var admin = Admin;
        var before = factory.Identity.IntrospectionCount;

        (await admin.SendAsync("{ customers { totalCount } }")).HasErrors.Should().BeFalse();
        (await admin.SendAsync("{ customers { totalCount } }")).HasErrors.Should().BeFalse();

        factory.Identity.IntrospectionCount.Should().BeGreaterThanOrEqualTo(before + 2, "the same token is sent to Identity on each request");
    }

    [Fact]
    public async Task Tokens_the_identity_service_does_not_know_are_rejected()
    {
        var result = await factory.GraphQL("token-that-identity-never-issued").SendAsync("{ customers { totalCount } }");

        result.ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
    }

    [Fact]
    public async Task Signing_out_at_the_identity_service_takes_effect_on_the_next_request()
    {
        var token = factory.Identity.SignIn(_tenant, FakeIdentityService.AllCustomerPermissions);
        (await factory.GraphQL(token).SendAsync("{ customers { totalCount } }")).HasErrors.Should().BeFalse();

        factory.Identity.SignOut(token);

        (await factory.GraphQL(token).SendAsync("{ customers { totalCount } }")).ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
    }

    [Fact]
    public async Task Requests_are_rejected_while_the_identity_service_is_unreachable()
    {
        var admin = Admin;
        factory.Identity.Unreachable = true;
        try
        {
            (await admin.SendAsync("{ customers { totalCount } }")).ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
        }
        finally
        {
            factory.Identity.Unreachable = false;
        }
    }

    [Fact]
    public async Task Requests_are_rejected_when_this_service_is_not_a_registered_identity_client()
    {
        using var misconfigured = factory.WithWebHostBuilder(b => b.UseSetting("IdentityService:ClientSecret", "wrong-secret"));
        var client = new GraphQLClient(misconfigured.CreateClient(), factory.Identity.SignIn(_tenant, FakeIdentityService.AllCustomerPermissions));

        (await client.SendAsync("{ customers { totalCount } }")).ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED");
    }

    [Fact]
    public async Task Subgraph_exposes_Customer_as_a_federation_entity()
    {
        var result = await factory.GraphQL().SendAsync("{ _service { sdl } }");

        var sdl = result.Data("_service").GetProperty("sdl").GetString();
        sdl.Should().Contain("type Customer @key(fields: \"id\")");
    }

    [Fact]
    public async Task Gateway_can_resolve_a_customer_reference()
    {
        var id = (await RegisterAsync()).GetProperty("id").GetGuid();

        var result = await Admin.SendAsync(
            """
            query($representations: [_Any!]!) {
              _entities(representations: $representations) { ... on Customer { id fullName } }
            }
            """,
            new { representations = new[] { new { __typename = "Customer", id } } });

        result.HasErrors.Should().BeFalse(result.ToString());
        result.Data("_entities")[0].GetProperty("fullName").GetString().Should().Be("Jane Doe");
    }
}
