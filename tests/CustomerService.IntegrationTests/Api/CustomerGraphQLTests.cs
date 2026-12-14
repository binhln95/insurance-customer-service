using System.Text.Json;
using FluentAssertions;

namespace CustomerService.IntegrationTests.Api;

/// <summary>End-to-end: GraphQL request -> JWT (keys from Identity) + permission policy -> MediatR -> domain -> Postgres.</summary>
public class CustomerGraphQLTests(CustomerApiFactory factory) : IClassFixture<CustomerApiFactory>
{
    private const string CustomerFields = """
        id tenantId customerNumber type status displayName activatedAt deactivationReason primaryEmail primaryPhone
        individual { firstName middleName lastName fullName dateOfBirth gender nationality }
        corporate { legalName tradingName registrationNumber registrationCountry taxIdentificationNumber incorporationDate }
        contacts { id type value isPrimary }
        addresses { id type line1 city postalCode countryCode isPrimary }
        identifications { id type maskedNumber issuingCountry expiryDate }
        """;

    private const string RegisterIndividual = $$"""
        mutation($input: RegisterIndividualCustomerInput!) { registerIndividualCustomer(input: $input) { {{CustomerFields}} } }
        """;

    private const string RegisterCorporate = $$"""
        mutation($input: RegisterCorporateCustomerInput!) { registerCorporateCustomer(input: $input) { {{CustomerFields}} } }
        """;

    private const string GetQuery = $$"""
        query($id: UUID!) { customer(id: $id) { {{CustomerFields}} } }
        """;

    private readonly Guid _tenant = Guid.NewGuid();

    private GraphQLClient Admin => factory.GraphQL(TestTokens.For(_tenant, TestTokens.AllCustomerPermissions));

    private static readonly object SingaporeAddress = new
    {
        type = "RESIDENTIAL",
        line1 = "1 Raffles Place",
        city = "Singapore",
        postalCode = "048616",
        countryCode = "sg",
    };

    private static object IndividualInput(
        string first = "Jane",
        string last = "Doe",
        string? email = null,
        bool activate = true,
        bool acknowledge = false,
        string? nationalId = null,
        string? phone = null) => new
    {
        input = new
        {
            firstName = first,
            lastName = last,
            dateOfBirth = "1990-05-17",
            gender = "FEMALE",
            nationality = "sg",
            contacts = new object[]
            {
                new { type = "EMAIL", value = email ?? $"{first}.{Guid.NewGuid():N}@example.com" },
                new { type = "PHONE", value = phone ?? $"+65 9{Random.Shared.Next(1_000_000, 9_999_999)}" },
            },
            addresses = new[] { SingaporeAddress },
            identifications = nationalId is null
                ? Array.Empty<object>()
                : [new { type = "NATIONAL_ID", number = nationalId, issuingCountry = "SG" }],
            activate,
            acknowledgePotentialDuplicates = acknowledge,
        },
    };

    private static object CorporateInput(string registrationNumber, bool withRegisteredAddress = false) => new
    {
        input = new
        {
            legalName = "Acme Pte. Ltd.",
            tradingName = "Acme",
            registrationNumber,
            registrationCountry = "SG",
            incorporationDate = "2019-04-01",
            contacts = new[] { new { type = "EMAIL", value = $"finance.{Guid.NewGuid():N}@acme.example.com" } },
            addresses = withRegisteredAddress
                ? new object[] { new { type = "REGISTERED", line1 = "2 Shenton Way", city = "Singapore", countryCode = "SG" } }
                : [new { type = "MAILING", line1 = "PO Box 1", city = "Singapore", countryCode = "SG" }],
        },
    };

    private async Task<JsonElement> RegisterAsync(object? input = null, GraphQLClient? client = null)
    {
        var result = await (client ?? Admin).SendAsync(RegisterIndividual, input ?? IndividualInput());
        result.HasErrors.Should().BeFalse(result.ToString());
        return result.Data("registerIndividualCustomer");
    }

    private static Guid Id(JsonElement customer) => customer.GetProperty("id").GetGuid();

    [Fact]
    public async Task Register_an_individual_then_read_it_back_by_id_and_number()
    {
        var registered = await RegisterAsync();

        registered.GetProperty("tenantId").GetGuid().Should().Be(_tenant);
        registered.GetProperty("type").GetString().Should().Be("INDIVIDUAL");
        registered.GetProperty("status").GetString().Should().Be("ACTIVE");
        registered.GetProperty("customerNumber").GetString().Should().MatchRegex("^CUS-\\d{8}$");
        registered.GetProperty("displayName").GetString().Should().Be("Jane Doe");
        registered.GetProperty("individual").GetProperty("nationality").GetString().Should().Be("SG");
        registered.GetProperty("corporate").ValueKind.Should().Be(JsonValueKind.Null);
        registered.GetProperty("primaryPhone").GetString().Should().MatchRegex(@"^\+659\d{7}$", "separators are removed");
        registered.GetProperty("addresses")[0].GetProperty("isPrimary").GetBoolean().Should().BeTrue();

        var byId = await Admin.SendAsync(GetQuery, new { id = Id(registered) });
        byId.Data("customer").GetProperty("primaryEmail").GetString().Should().Be(registered.GetProperty("primaryEmail").GetString());

        var byNumber = await Admin.SendAsync(
            "query($n: String!) { customerByNumber(customerNumber: $n) { id } }",
            new { n = registered.GetProperty("customerNumber").GetString()!.ToLowerInvariant() });
        byNumber.Data("customerByNumber").GetProperty("id").GetGuid().Should().Be(Id(registered));
    }

    [Fact]
    public async Task Customer_numbers_increase_within_the_tenant()
    {
        var first = (await RegisterAsync()).GetProperty("customerNumber").GetString();
        var second = (await RegisterAsync(IndividualInput("John", "Smith"))).GetProperty("customerNumber").GetString();

        first.Should().Be("CUS-00000001");
        second.Should().Be("CUS-00000002");
    }

    [Fact]
    public async Task Corporate_customer_needs_a_registered_address_before_activation()
    {
        var result = await Admin.SendAsync(RegisterCorporate, CorporateInput("201912345K"));
        result.HasErrors.Should().BeFalse(result.ToString());
        var corporate = result.Data("registerCorporateCustomer");
        corporate.GetProperty("status").GetString().Should().Be("REGISTERED");
        corporate.GetProperty("corporate").GetProperty("legalName").GetString().Should().Be("Acme Pte. Ltd.");
        var id = Id(corporate);

        const string activate = "mutation($id: UUID!) { activateCustomer(input: { customerId: $id }) { status } }";
        var refused = await Admin.SendAsync(activate, new { id });
        refused.ErrorCode.Should().Be("DOMAIN_ERROR");
        refused.Extension("reason").Should().Be("customer.activation_requirements_not_met");

        var added = await Admin.SendAsync(
            """
            mutation($id: UUID!) {
              addCustomerAddress(input: { customerId: $id, address: { type: REGISTERED, line1: "2 Shenton Way", city: "Singapore", countryCode: "SG" } }) { id }
            }
            """,
            new { id });
        added.HasErrors.Should().BeFalse(added.ToString());

        (await Admin.SendAsync(activate, new { id })).Data("activateCustomer").GetProperty("status").GetString().Should().Be("ACTIVE");
    }

    [Fact]
    public async Task Lifecycle_deactivate_makes_the_customer_read_only_until_reactivated()
    {
        var id = Id(await RegisterAsync());

        var deactivated = await Admin.SendAsync(
            "mutation($id: UUID!) { deactivateCustomer(input: { customerId: $id, reason: \"Customer request\" }) { status deactivationReason } }",
            new { id });
        deactivated.Data("deactivateCustomer").GetProperty("status").GetString().Should().Be("INACTIVE");

        var change = await Admin.SendAsync(
            "mutation($id: UUID!) { addCustomerContact(input: { customerId: $id, contact: { type: EMAIL, value: \"new@example.com\" } }) { id } }",
            new { id });
        change.ErrorCode.Should().Be("DOMAIN_ERROR");
        change.Extension("reason").Should().Be("customer.inactive");

        var reactivated = await Admin.SendAsync(
            "mutation($id: UUID!) { reactivateCustomer(input: { customerId: $id, reason: \"Came back\" }) { status } }",
            new { id });
        reactivated.Data("reactivateCustomer").GetProperty("status").GetString().Should().Be("ACTIVE");
    }

    [Fact]
    public async Task Changing_the_legal_name_requires_a_reason()
    {
        var id = Id(await RegisterAsync());
        const string update = """
            mutation($input: UpdateIndividualProfileInput!) { updateIndividualProfile(input: $input) { displayName } }
            """;
        object Input(string? reason) => new
        {
            input = new { customerId = id, firstName = "Jane", lastName = "Smith", dateOfBirth = "1990-05-17", gender = "FEMALE", reason },
        };

        (await Admin.SendAsync(update, Input(null))).Extension("reason").Should().Be("customer.reason_required");

        var renamed = await Admin.SendAsync(update, Input("Marriage certificate"));
        renamed.Data("updateIndividualProfile").GetProperty("displayName").GetString().Should().Be("Jane Smith");
    }

    [Fact]
    public async Task Contacts_keep_one_primary_per_type()
    {
        var customer = await RegisterAsync();
        var id = Id(customer);

        var added = await Admin.SendAsync(
            """
            mutation($id: UUID!) {
              addCustomerContact(input: { customerId: $id, contact: { type: EMAIL, value: "Second@Example.com" }, makePrimary: true }) {
                primaryEmail contacts { type value isPrimary }
              }
            }
            """,
            new { id });

        var result = added.Data("addCustomerContact");
        result.GetProperty("primaryEmail").GetString().Should().Be("second@example.com");
        result.GetProperty("contacts").EnumerateArray()
            .Count(c => c.GetProperty("type").GetString() == "EMAIL" && c.GetProperty("isPrimary").GetBoolean())
            .Should().Be(1);
    }

    [Fact]
    public async Task Identification_numbers_are_masked_unless_the_caller_may_see_them()
    {
        var customer = await RegisterAsync(IndividualInput(nationalId: "S1234567D"));
        var id = Id(customer);
        customer.GetProperty("identifications")[0].GetProperty("maskedNumber").GetString().Should().Be("*****567D");

        const string fullNumber = "query($id: UUID!) { customer(id: $id) { identifications { number } } }";

        var withoutPermission = await Admin.SendAsync(fullNumber, new { id });
        withoutPermission.ErrorCode.Should().Be("AUTH_NOT_AUTHORIZED");

        var sensitive = factory.GraphQL(TestTokens.For(_tenant, "customer:read", "customer:read_sensitive"));
        var withPermission = await sensitive.SendAsync(fullNumber, new { id });
        withPermission.HasErrors.Should().BeFalse(withPermission.ToString());
        withPermission.Data("customer").GetProperty("identifications")[0].GetProperty("number").GetString().Should().Be("S1234567D");

        const string search = "{ customers(identificationNumber: \"s1234567-d\") { totalCount } }";
        (await Admin.SendAsync(search)).ErrorCode.Should().Be("AUTH_NOT_AUTHORIZED");
        (await sensitive.SendAsync(search)).Data("customers").GetProperty("totalCount").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Likely_duplicates_must_be_acknowledged()
    {
        const string phone = "+65 6123 4567";
        var existing = await RegisterAsync(IndividualInput(email: "jane.twin@example.com", phone: phone));

        var check = await Admin.SendAsync(
            "query($individual: RegisterIndividualCustomerInput) { potentialDuplicateCustomers(individual: $individual) { customerId reasons isDefinite } }",
            new { individual = ((dynamic)IndividualInput(email: "jane.twin@example.com", phone: phone)).input });
        check.HasErrors.Should().BeFalse(check.ToString());
        var match = check.Data("potentialDuplicateCustomers")[0];
        match.GetProperty("customerId").GetGuid().Should().Be(Id(existing));
        match.GetProperty("reasons").EnumerateArray().Select(r => r.GetString())
            .Should().BeEquivalentTo("SAME_NAME_AND_DATE_OF_BIRTH", "SAME_EMAIL", "SAME_PHONE");

        var refused = await Admin.SendAsync(RegisterIndividual, IndividualInput(email: "jane.twin@example.com", phone: phone));
        refused.ErrorCode.Should().Be("POTENTIAL_DUPLICATE");
        refused.Root.GetProperty("errors")[0].GetProperty("extensions").GetProperty("matches")[0]
            .GetProperty("customerId").GetGuid().Should().Be(Id(existing));

        await RegisterAsync(IndividualInput(email: "jane.twin@example.com", phone: phone, acknowledge: true));
    }

    [Fact]
    public async Task A_definite_duplicate_cannot_be_registered()
    {
        await RegisterAsync(IndividualInput(nationalId: "S7654321A"));

        var result = await Admin.SendAsync(RegisterIndividual, IndividualInput("Someone", "Else", nationalId: "s 7654321 a", acknowledge: true));

        result.ErrorCode.Should().Be("DUPLICATE_CUSTOMER");

        var corporate = await Admin.SendAsync(RegisterCorporate, CorporateInput("202000001X"));
        corporate.HasErrors.Should().BeFalse(corporate.ToString());
        (await Admin.SendAsync(RegisterCorporate, CorporateInput("2020-00001-X"))).ErrorCode.Should().Be("DUPLICATE_CUSTOMER");
    }

    [Fact]
    public async Task Audit_trail_records_who_changed_what_and_requires_audit_read()
    {
        var auditor = factory.GraphQL(TestTokens.ForSubject("user-123", _tenant, [.. TestTokens.AllCustomerPermissions, "audit:read"]));
        var id = Id(await RegisterAsync(client: auditor));
        await auditor.SendAsync(
            "mutation($id: UUID!) { deactivateCustomer(input: { customerId: $id, reason: \"Fraud suspected\" }) { id } }",
            new { id });

        const string trail = "query($id: UUID!) { customer(id: $id) { auditTrail { totalCount items { action actorId reason changedFields } } } }";

        (await Admin.SendAsync(trail, new { id })).ErrorCode.Should().Be("AUTH_NOT_AUTHORIZED");

        var result = await auditor.SendAsync(trail, new { id });
        result.HasErrors.Should().BeFalse(result.ToString());
        var items = result.Data("customer").GetProperty("auditTrail").GetProperty("items");
        var newest = items[0];
        newest.GetProperty("action").GetString().Should().Be("CustomerDeactivated");
        newest.GetProperty("actorId").GetString().Should().Be("user-123");
        newest.GetProperty("reason").GetString().Should().Be("Fraud suspected");
        items.EnumerateArray().Select(i => i.GetProperty("action").GetString()).Should().Contain("CustomerRegistered");
    }

    [Fact]
    public async Task Search_filters_by_type_name_email_and_status()
    {
        var jane = await RegisterAsync(IndividualInput("Jane", "Searchable"));
        await RegisterAsync(IndividualInput("John", "Searchable", activate: false));
        await Admin.SendAsync(RegisterCorporate, CorporateInput("201988888S"));

        var result = await Admin.SendAsync(
            """
            query($email: String) {
              byName: customers(name: "searchable", pageSize: 1) { totalCount totalPages hasNextPage items { displayName } }
              corporate: customers(type: CORPORATE) { totalCount }
              registered: customers(status: REGISTERED, type: INDIVIDUAL) { items { displayName } }
              byEmail: customers(email: $email) { items { id } }
            }
            """,
            new { email = jane.GetProperty("primaryEmail").GetString()!.ToUpperInvariant() });

        result.HasErrors.Should().BeFalse(result.ToString());
        result.Data("byName").GetProperty("totalCount").GetInt32().Should().Be(2);
        result.Data("byName").GetProperty("hasNextPage").GetBoolean().Should().BeTrue();
        result.Data("byName").GetProperty("items")[0].GetProperty("displayName").GetString().Should().Be("Jane Searchable");
        result.Data("corporate").GetProperty("totalCount").GetInt32().Should().Be(1);
        result.Data("registered").GetProperty("items")[0].GetProperty("displayName").GetString().Should().Be("John Searchable");
        result.Data("byEmail").GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(Id(jane));
    }

    [Fact]
    public async Task All_customers_returns_every_customer_of_the_tenant()
    {
        await RegisterAsync(IndividualInput("Zoe", "Zimmer"));
        await RegisterAsync(IndividualInput("Adam", "Abbott"));

        var result = await Admin.SendAsync("{ allCustomers { displayName contacts { value } } }");

        result.HasErrors.Should().BeFalse(result.ToString());
        result.Data("allCustomers").EnumerateArray().Select(c => c.GetProperty("displayName").GetString())
            .Should().Equal("Adam Abbott", "Zoe Zimmer");
    }

    [Fact]
    public async Task Invalid_input_returns_every_validation_error()
    {
        var result = await Admin.SendAsync(
            RegisterIndividual,
            new { input = new { firstName = "", lastName = "", dateOfBirth = "1990-01-01", gender = "MALE", nationality = "SGP" } });

        result.ErrorCode.Should().Be("VALIDATION_ERROR");
        result.Root.GetProperty("errors")[0].GetProperty("extensions").GetProperty("errors").EnumerateArray()
            .Select(e => e.GetProperty("property").GetString())
            .Should().BeEquivalentTo("FirstName", "LastName", "Nationality");
    }

    [Fact]
    public async Task Unknown_customer_is_null_on_query_and_not_found_on_mutation()
    {
        var unknown = Guid.NewGuid();

        (await Admin.SendAsync(GetQuery, new { id = unknown })).Data("customer").ValueKind.Should().Be(JsonValueKind.Null);

        var mutation = await Admin.SendAsync(
            "mutation($id: UUID!) { activateCustomer(input: { customerId: $id }) { id } }",
            new { id = unknown });
        mutation.ErrorCode.Should().Be("NOT_FOUND");
    }

    [Fact]
    public async Task Customers_are_isolated_by_tenant()
    {
        var id = Id(await RegisterAsync());
        var otherTenant = factory.GraphQL(TestTokens.For(Guid.NewGuid(), TestTokens.AllCustomerPermissions));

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
        var readOnly = factory.GraphQL(TestTokens.For(_tenant, "customer:read"));

        var result = await readOnly.SendAsync(RegisterIndividual, IndividualInput());

        result.ErrorCode.Should().Be("AUTH_NOT_AUTHORIZED");
    }

    [Fact]
    public async Task Tokens_are_verified_with_the_keys_published_by_the_identity_service()
    {
        var result = await Admin.SendAsync("{ customers { totalCount } }");

        result.HasErrors.Should().BeFalse(result.ToString());
        factory.Identity.RequestCount.Should().BeGreaterThan(0, "keys come from Identity's discovery document");
    }

    public static TheoryData<string, Func<Guid, string>> RejectedTokens => new()
    {
        { "signed with a key Identity did not publish", t => TestTokens.SignedWithUnknownKey(t, TestTokens.AllCustomerPermissions) },
        { "signed with a shared HMAC secret", t => TestTokens.SignedWithSharedSecret(t, TestTokens.AllCustomerPermissions) },
        { "tampered with", t => TestTokens.For(t, TestTokens.AllCustomerPermissions)[..^4] + "AAAA" },
        { "from another issuer", t => TestTokens.WithIssuerAndAudience(t, "https://evil.example.com", TestTokens.Audience) },
        { "for another audience", t => TestTokens.WithIssuerAndAudience(t, TestTokens.Issuer, "another-api") },
        { "expired", TestTokens.Expired },
        { "not a JWT", _ => "not-a-jwt" },
    };

    [Theory]
    [MemberData(nameof(RejectedTokens))]
    public async Task Invalid_tokens_are_rejected(string because, Func<Guid, string> token)
    {
        var result = await factory.GraphQL(token(_tenant)).SendAsync("{ customers { totalCount } }");

        result.ErrorCode.Should().Be("AUTH_NOT_AUTHENTICATED", because);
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
        var id = Id(await RegisterAsync());

        var result = await Admin.SendAsync(
            """
            query($representations: [_Any!]!) {
              _entities(representations: $representations) { ... on Customer { id displayName customerNumber } }
            }
            """,
            new { representations = new[] { new { __typename = "Customer", id } } });

        result.HasErrors.Should().BeFalse(result.ToString());
        result.Data("_entities")[0].GetProperty("displayName").GetString().Should().Be("Jane Doe");
    }
}
