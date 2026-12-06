# insurance-customer-service

Customer bounded context of the Insurance Platform: who the insurer's customers are, and how to reach them (name, date of birth, contact details, addresses). Built on **.NET 8** with **Clean Architecture** and **DDD**, and exposed as an Apollo Federation **GraphQL subgraph** (Hot Chocolate).

Other services refer to a customer only by its `id`. They never read this service's database.

## Getting started

Requirements: the .NET SDK pinned in `global.json` (10.0.4xx, which builds the `net8.0` projects) and Docker. To call the API you also need `insurance-identity-service` running on `http://localhost:5007`: users sign in there, and it checks every token this API receives.

```bash
docker compose up --build                  # API on http://localhost:5001/graphql, Postgres on localhost:15432
```

Or run the API from source against the compose database:

```bash
docker compose up -d customer-db
dotnet run --project src/CustomerService.Api      # http://localhost:5001/graphql/ (migrations run at startup)
```

> **Only the .NET 10 runtime installed?** The projects target `net8.0`. Set `DOTNET_ROLL_FORWARD=Major` to run them (and `dotnet ef`) on a newer runtime. The VS Code launch configuration and `launchSettings.json` already set it.

Then sign in at the Identity service and call this API with the access token it returns:

```bash
TOKEN=$(curl -s http://localhost:5007/graphql -H 'Content-Type: application/json' \
  -d '{"query":"mutation { login(input: {tenantCode: \"demo\", email: \"<email>\", password: \"<password>\"}) { accessToken } }"}' \
  | python3 -c 'import sys, json; print(json.load(sys.stdin)["data"]["login"]["accessToken"])')

curl -s http://localhost:5001/graphql \
  -H 'Content-Type: application/json' \
  -H "Authorization: Bearer $TOKEN" \
  -d '{"query":"mutation { registerCustomer(input: {firstName: \"Jane\", lastName: \"Doe\", dateOfBirth: \"1990-05-17\", gender: FEMALE, email: \"jane@example.com\", address: {type: RESIDENTIAL, line1: \"1 Raffles Place\", city: \"Singapore\", countryCode: \"SG\"}}) { id fullName addresses { city isPrimary } } }"}'
```

Open `http://localhost:5001/graphql/` in a browser for the Nitro IDE (schema explorer and query editor). Add the `Authorization` header there too.

| Endpoint | Purpose |
|---|---|
| `POST /graphql` | GraphQL API. `GET` in a browser opens Nitro. |
| `GET /health` | Liveness: the process is up. Checks nothing else. |
| `GET /health/ready` | Readiness: the database is reachable too. |

## Project structure

```
insurance-customer-service/
├── src/
│   ├── CustomerService.Api/             # Presentation: GraphQL schema, auth, Program.cs (composition root)
│   ├── CustomerService.Application/     # Use cases (CQRS), DTOs, ports: generic repository, unit of work
│   ├── CustomerService.Domain/          # Customer aggregate, value objects, domain events (no dependencies)
│   └── CustomerService.Infrastructure/  # EF Core + PostgreSQL: DbContext, generic repository, migrations
├── tests/
│   ├── CustomerService.UnitTests/       # Domain, application and architecture tests
│   └── CustomerService.IntegrationTests/# Persistence and GraphQL API tests on real Postgres (Testcontainers)
├── Dockerfile
├── docker-compose.yml
└── CustomerService.sln
```

The projects are named `CustomerService.*` rather than `Customer.*` so the root namespace does not clash with the `Customer` aggregate.

### Dependency rule

```
Api ──► Application ──► Domain
 │           ▲
 └──► Infrastructure
```

- `Domain` references nothing.
- `Application` references only `Domain`. It defines the interfaces (ports) that `Infrastructure` implements.
- `Api` wires everything together through `AddApplication()` and `AddInfrastructure()`.
- `tests/CustomerService.UnitTests/Architecture/LayerDependencyTests.cs` enforces these rules. It also checks that handlers are sealed and that entities have no public setters.

### Request flow (CQRS with MediatR)

```
GraphQL resolver ──► ISender.Send(command/query)
                       └─► LoggingBehavior ─► ValidationBehavior ─► Handler ─► IRepository<Customer, CustomerId> ─► Customer (domain)
                                                                       └─► IUnitOfWork.SaveChangesAsync  (state + outbox, one transaction)
```

Layout inside each layer:

```
CustomerService.Domain/
├── Common/                   # Entity, AggregateRoot, DomainEvent, DomainException, Guard, Uuid7
└── Customers/                # Customer (root), CustomerAddress (child), value objects, events, enums
CustomerService.Application/
├── Common/
│   ├── Behaviors/            # MediatR pipeline: logging, validation
│   ├── Exceptions/           # Validation, NotFound, Conflict, Concurrency, Forbidden
│   ├── Interfaces/           # IRepository / IReadRepository, IUnitOfWork, ITenantContext, IDateTimeProvider
│   ├── Models/               # PagedResult<T>
│   ├── Messaging/            # ICommand / IQuery / handler abstractions
│   └── Specifications/       # ISpecification<T>, Specification<T>
└── Features/Customers/
    ├── Common/               # CustomerDto, AddressInput, shared validation rules
    ├── Specifications/       # CustomerByEmailSpec, CustomerSearchSpec
    └── <UseCase>/            # <UseCase>Command|Query, sealed handler, validator
CustomerService.Infrastructure/
├── Persistence/
│   ├── Configurations/       # EF Core mappings
│   ├── Converters/           # Strongly-typed ids, value objects, snake_case enums
│   ├── Migrations/
│   ├── Outbox/
│   ├── Repositories/         # Repository<TAggregate, TId>, SpecificationEvaluator
│   └── CustomerDbContext.cs  # Unit of work, tenant filter, versioning, outbox
└── Services/
CustomerService.Api/
├── Auth/                     # JWT validation, permission policies, tenant from token
└── GraphQL/                  # Query / Mutation, object and input types, error filter
```

## Domain model (DDD)

`Customer` is the only aggregate. It is loaded and saved as a whole, and its addresses are changed only through methods on it.

| Concept | Kind | Rules (invariants) |
|---|---|---|
| `Customer` | Aggregate root | Belongs to exactly one tenant (`TenantId`, from Identity). Date of birth is not in the future and at most 130 years ago. A **deactivated** customer cannot be changed until it is reactivated. Deactivation needs a reason. Deactivating or reactivating twice does nothing. |
| `CustomerAddress` | Child entity | At most 10 per customer. **Exactly one is primary** whenever there are any: the first address added always becomes primary, and removing the primary promotes the oldest remaining address. |
| `PersonName` | Value object | First and last name required, middle name optional (blank becomes none). Each at most 100 characters. |
| `Email` | Value object | Trimmed and lower-cased. Unique among a tenant's customers. |
| `PhoneNumber` | Value object | Stored in E.164 form: `+65 6123-4567` becomes `+6561234567`. |
| `PostalAddress` | Value object | Line 1 and city required. Country is an ISO 3166-1 alpha-2 code (`SG`, `VN`) and is upper-cased. |

Building blocks:

- **Strongly-typed ids** (`CustomerId`, `AddressId`) are UUIDv7, so new rows append to the end of indexes.
- **Value objects** validate on creation, so an invalid instance cannot exist. They compare by value (C# records).
- **Domain events** (`CustomerRegistered`, `CustomerAddressAdded`, `CustomerDeactivated`, …) are raised by the root and saved to the outbox. They carry ids only, never personal data, because they may be published to other services.
- **Rule violations** throw `DomainException` with a stable `Code`, such as `customer.deactivated`.
- **Time** is passed in (`DateTime utcNow`) and never read inside the domain, so domain tests are deterministic.

## Generic repository

There is **one repository implementation for every aggregate**. `Repository<TAggregate, TId>` is registered as an open generic, so a new aggregate needs no repository class.

```csharp
// Application/Common/Interfaces/IRepository.cs
public interface IReadRepository<TAggregate, in TId>
{
    Task<TAggregate?> GetByIdAsync(TId id, CancellationToken ct = default);
    Task<bool> ExistsAsync(TId id, CancellationToken ct = default);
    Task<TAggregate?> FirstOrDefaultAsync(ISpecification<TAggregate> spec, CancellationToken ct = default);
    Task<IReadOnlyList<TAggregate>> ListAsync(ISpecification<TAggregate> spec, CancellationToken ct = default);
    Task<int> CountAsync(ISpecification<TAggregate> spec, CancellationToken ct = default);   // ignores paging
    Task<bool> AnyAsync(ISpecification<TAggregate> spec, CancellationToken ct = default);
}

public interface IRepository<TAggregate, in TId> : IReadRepository<TAggregate, TId>
{
    void Add(TAggregate aggregate);      // staged; written by IUnitOfWork.SaveChangesAsync
    void Update(TAggregate aggregate);   // only for aggregates not loaded in this unit of work
    void Remove(TAggregate aggregate);
}
```

```csharp
// Infrastructure/DependencyInjection.cs
services.AddScoped(typeof(IRepository<,>), typeof(Repository<,>));
services.AddScoped(typeof(IReadRepository<,>), typeof(Repository<,>));
```

Handlers depend on `IRepository<Customer, CustomerId>` for writes and `IReadRepository<Customer, CustomerId>` for queries.

**Queries are specifications.** Instead of adding a method such as `GetByEmailAsync` to a repository, describe the query as a class in the Application layer. `SpecificationEvaluator` in Infrastructure turns it into SQL.

```csharp
public sealed class CustomerSearchSpec : Specification<Customer>
{
    public CustomerSearchSpec(string? name, Email? email, CustomerStatus? status, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(name)) Where(c => c.Name.LastName.ToLower().Contains(name.ToLower()) /* … */);
        if (email is not null) Where(c => c.Email == email);       // Where() calls are combined with AND
        if (status is { } s) Where(c => c.Status == s);

        AddOrderBy(c => c.Name.LastName);
        AddOrderBy(c => c.Name.FirstName);
        AddOrderBy(c => c.Id);                                       // stable order across pages
        ApplyPaging(page, pageSize);
        ApplyNoTracking();                                           // read-only results
    }
}

var total = await customers.CountAsync(spec, ct);
var items = await customers.ListAsync(spec, ct);
```

What the generic repository relies on:

- **Whole aggregates.** Child entities are mapped as EF Core *owned* types, so they are always loaded and saved with their root, and `GetByIdAsync` needs no `Include`. A specification can still add `AddInclude(...)` for navigations that are not owned.
- **Tenant isolation.** The repository does not filter by tenant. `CustomerDbContext` applies a global query filter (`TenantId == current tenant`), so every repository call only sees the caller's tenant. A request without a tenant sees nothing.
- **Strongly-typed ids.** `GetByIdAsync` builds `e => e.Id == id` as an expression tree, so EF Core translates it through the id's value converter and sends the id as a parameter.
- **A custom repository is the exception.** Derive from `Repository<TAggregate, TId>` only when a query cannot be expressed as a specification, such as raw SQL or a bulk update.

## Database

PostgreSQL 16, schema `customer`, snake_case names. Only EF Core migrations in `src/CustomerService.Infrastructure/Persistence/Migrations` create and change the database.

```
customers ──< customer_addresses      (owned by the customer; cascade delete)
outbox_messages                        domain events waiting to be published
```

| Table | Notes |
|---|---|
| `customers` | Name columns (`first_name`, `middle_name`, `last_name`) are the `PersonName` value object, stored in the same row. `email` is `citext`, unique per tenant (`ix_customers_tenant_id_email`). `ix_customers_tenant_id_name (tenant_id, last_name, first_name)` backs search; the migration creates it with raw SQL because EF Core cannot declare an index across an entity and its owned type. |
| `customer_addresses` | One row per address. Its `PostalAddress` columns are stored in the same row. |
| `outbox_messages` | `CustomerDbContext.SaveChangesAsync` writes every raised domain event here, in the same transaction as the change (transactional outbox). |

How the code maps onto the tables:

- **Shadow columns.** Aggregate roots get three columns that are kept out of the domain model: `created_at`, `updated_at` and `version`.
- **`version` is the optimistic-concurrency token for the whole aggregate.** It is bumped on every save that changes the aggregate, including a change to an address row only. Two concurrent edits of the same customer therefore fail, and the API returns `CONCURRENCY_CONFLICT`.
- **Enums** are stored as snake_case `text` (`active`, `residential`) with `CHECK` constraints, not Postgres `ENUM` types, so adding a value is a simple migration.
- **Unique email race.** Two requests registering the same email at the same moment both pass the application check. The unique index then rejects the second, which is reported as `CONFLICT` (`customer.email_taken`), not as a server error.

Working with the database:

```bash
docker compose up -d customer-db           # Postgres on localhost:15432 (postgres/postgres, db "customer")
dotnet tool restore                        # installs dotnet-ef from .config/dotnet-tools.json

# Apply migrations without starting the API
dotnet ef database update -p src/CustomerService.Infrastructure -s src/CustomerService.Api

# Add a migration after changing the model
dotnet ef migrations add <Name> -p src/CustomerService.Infrastructure -s src/CustomerService.Api -o Persistence/Migrations

# Look at the data
docker exec -it insurance-customer-db psql -U postgres -d customer -c '\dt customer.*'
```

- **Migrations at startup** run when `Database__ApplyMigrationsOnStartup=true`. F5, `dotnet run` and `docker compose` set it. It is off by default: in production, run migrations as a deploy step.
- **Postgres is on host port 15432**, not 5432, so it can run next to the Identity service's database.

## GraphQL API

All operations are on `/graphql`, and every one requires an access token (`Authorization: Bearer <token>`) with a `tenant_id` claim and the listed permission. Every operation acts on the caller's tenant only.

| Operation | Permission | What it does |
|---|---|---|
| `customer(id)` | `customer:read` | The customer, or `null` if this tenant has no customer with that id. |
| `customers(name, email, status, page = 1, pageSize = 20)` | `customer:read` | A page of customers sorted by last name, then first name. `name` matches part of any name; `email` must match exactly. `pageSize` is at most 100. |
| `allCustomers(status)` | `customer:read` | Every customer of the tenant with full details (addresses included), sorted by last name, then first name. `status` is optional. Not paged: for large tenants use `customers`. |
| `registerCustomer(input)` | `customer:create` | Creates a customer, optionally with a first address, which becomes primary. |
| `updateCustomerPersonalDetails(input)` | `customer:update` | Name, date of birth, gender. |
| `updateCustomerContactDetails(input)` | `customer:update` | Email and phone. A null phone removes it. |
| `addCustomerAddress(input)` | `customer:update` | `makePrimary: true` makes it the primary address. |
| `updateCustomerAddress(input)` / `removeCustomerAddress(input)` / `setPrimaryCustomerAddress(input)` | `customer:update` | |
| `deactivateCustomer(input: {customerId, reason})` / `reactivateCustomer(input)` | `customer:deactivate` | |

Every mutation returns the customer as it is after the change. Addresses are listed primary first.

**Federation.** `Customer` is an entity with `@key(fields: "id")`. Another subgraph can return a `Customer` by id, and the gateway resolves its other fields here through `_entities`. Reading any `Customer` field requires `customer:read`, including through `_entities`.

**Errors** come back in `errors[0].extensions.code`:

| Code | Meaning |
|---|---|
| `AUTH_NOT_AUTHENTICATED` | No token, or the token is invalid or expired. |
| `AUTH_NOT_AUTHORIZED` | The token lacks the permission or the `tenant_id` claim. |
| `VALIDATION_ERROR` | Malformed input. `extensions.errors` lists `{ property, messages }`. |
| `DOMAIN_ERROR` | A business rule was violated. `extensions.reason` holds the rule, e.g. `customer.deactivated`, `customer.too_many_addresses`, `customer.phone_invalid`. |
| `NOT_FOUND` | A mutation targeted a customer this tenant does not have. |
| `CONFLICT` | `extensions.reason = customer.email_taken`: another customer of the tenant uses this email. |
| `CONCURRENCY_CONFLICT` | Someone else changed the customer at the same time. Reload and retry. |

### Authentication

**`insurance-identity-service` decides who is signed in, on every request.** This service never signs anyone in and does not check tokens itself: it sends each bearer token to Identity's token introspection endpoint (OAuth 2.0, RFC 7662) and accepts the request only if Identity answers that the token is active. All of it is set up in [Program.cs](src/CustomerService.Api/Program.cs).

```
client ──login────► Identity (/graphql)                          → access token
client ──Bearer───► Customer ──POST token──► Identity /connect/introspect   (as client "customer-service")
                             ◄── { active: true, sub, tenant_id, role[], permission[] }  or  { active: false }
                    Customer: active → claims → permission policies;  inactive → AUTH_NOT_AUTHENTICATED
```

- **Identity checks everything, at the time of the request:** signature and expiry, and also that the session was not logged out, the password was not changed, the user is not disabled and the tenant is active. A logout takes effect on the very next request, even though the token has not expired.
- **Claims come from Identity's answer**, not from the token: `tenant_id` (whose customers are visible) and `permission` (the user's *current* permissions). A permission removed in Identity stops working immediately. The `customer:*` permissions and the roles that hold them are defined in Identity's RBAC catalog.
- **This service is a registered client of Identity.** Identity answers introspection only for known clients. In development it seeds `customer-service` with the secret in `appsettings.Development.json`.

| Setting | Where | Value |
|---|---|---|
| `IdentityService:Authority` | `appsettings.Development.json` | `http://localhost:5007` (Identity on the host) |
| | `docker-compose.yml` | `http://host.docker.internal:5007`, override with `IDENTITY_AUTHORITY` |
| `IdentityService:ClientId`, `IdentityService:ClientSecret` | `appsettings.Development.json` | `customer-service` / `customer-service-dev-secret`. Outside development, take the secret from a secret store. |
| `IdentityService:RequireHttps` | `appsettings.Development.json` | `false` in development only, because Identity runs on plain HTTP locally. Startup fails on an `http://` authority otherwise. |
| `IdentityService:CacheSeconds` | not set | `0`: ask Identity on every request. A few seconds reduces the load on Identity, at the cost of a logout taking up to that long to apply. |

If Identity is not reachable, every request is rejected with `AUTH_NOT_AUTHENTICATED` until it is back.

## Tests

```bash
dotnet test                                # Docker must be running (integration tests use Testcontainers)
```

- **Unit tests** cover domain invariants and value objects, specifications evaluated in memory, a handler with NSubstitute, validators, and the architecture rules.
- **Integration tests** start their own throwaway Postgres container and apply the real migrations. They do not use the compose database.
  - `GenericRepositoryTests` covers the generic repository: round trip with owned children, tenant isolation, version bumps on child-only changes, concurrency, the email unique index, and specification paging and sorting in SQL.
  - `CustomerGraphQLTests` drives the real API: every use case, the error codes, tenant isolation, permissions, federation (`_service` and `_entities`), and authentication. A fake Identity service (`FakeIdentityService`) signs users in and answers the introspection calls through the handler's real HTTP channel. The tests check that every request is sent to Identity, and that requests are rejected for unknown tokens, after a sign-out, while Identity is down, and when this service's client secret is wrong.

CI (`.github/workflows/ci.yml`) builds and runs both test projects on every push and pull request to `main`.

## Before production

- **Customer self-service is not scoped.** In Identity's RBAC catalog the `CUSTOMER` role holds `customer:read`, so a signed-in end customer can currently read every customer in their tenant. Before exposing this to end customers, link a customer to its Identity user and restrict `CUSTOMER` callers to their own record.
- **The outbox has no publisher.** Events are stored in `outbox_messages`, but nothing sends them to SNS yet.
- **Personal data.** Names, dates of birth, emails, phones and addresses are stored in plain columns. Decide on encryption at rest, retention and the right to erasure (anonymisation) before real data arrives.
- **Gateway.** The subgraph is not yet listed in `insurance-graphql-gateway`. Add it to `config/development.yaml` (routing URL `http://host.docker.internal:5001/graphql`) and snapshot its schema.
