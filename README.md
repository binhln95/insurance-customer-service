# insurance-customer-service

Customer bounded context of the Insurance Platform: who the insurer's customers are, and how to reach them (name, date of birth, contact details, addresses). Built on **.NET 8** with **Clean Architecture** and **DDD**, and exposed as an Apollo Federation **GraphQL subgraph** (Hot Chocolate).

Other services refer to a customer only by its `id`. They never read this service's database.

## Getting started

Requirements: the .NET SDK pinned in `global.json` (10.0.4xx, which builds the `net8.0` projects) and Docker. To call the API you also need `insurance-identity-service` running on `http://localhost:5007`: users sign in there, and this API trusts the tokens it signs.

```bash
make up                                    # = docker compose up -d --build
                                           # API on http://localhost:5001/graphql, Postgres on localhost:15432
```

Or run the API from source against the compose database:

```bash
make run                                   # = docker compose up -d customer-db + dotnet run (migrations run at startup)
```

`make help` lists every shortcut:

| Command | What it does |
|---|---|
| `make up` / `make down` | Build and start the stack / stop it (data is kept) |
| `make db` | Start only Postgres, for F5 or `dotnet run` |
| `make logs` / `make ps` | Follow the API logs / show container status and health |
| `make restart` / `make rebuild` | Restart the API container / rebuild its image without cache |
| `make psql` | Open `psql` in the database container |
| `make reset-db` | Delete all local data and start fresh (asks first) |
| `make clean` | Remove containers, the data volume and the local image |
| `make test` | Run unit and integration tests |

Docker settings live in `.env`, which is optional: every value has a default. `make env` copies [.env.example](.env.example) to `.env`. It sets the host ports (`CUSTOMER_API_PORT`, `CUSTOMER_DB_PORT`), the local database credentials, `IDENTITY_AUTHORITY`, and `AUTH_DISABLED`. `AUTH_DISABLED` defaults to `true`; set it to `false` to require real tokens from Identity. The API container reports healthy once `/health/ready` answers, which means the database is reachable.

> **Only the .NET 10 runtime installed?** The projects target `net8.0`. Set `DOTNET_ROLL_FORWARD=Major` to run them (and `dotnet ef`) on a newer runtime. The VS Code launch configuration and `launchSettings.json` already set it.

Then sign in at the Identity service and call this API with the access token it returns:

```bash
TOKEN=$(curl -s http://localhost:5007/graphql -H 'Content-Type: application/json' \
  -d '{"query":"mutation { login(input: {tenantCode: \"demo\", email: \"<email>\", password: \"<password>\"}) { accessToken } }"}' \
  | python3 -c 'import sys, json; print(json.load(sys.stdin)["data"]["login"]["accessToken"])')

curl -s http://localhost:5001/graphql \
  -H 'Content-Type: application/json' \
  -H "Authorization: Bearer $TOKEN" \
  -d '{"query":"mutation { registerIndividualCustomer(input: {firstName: \"Jane\", lastName: \"Doe\", dateOfBirth: \"1990-05-17\", gender: FEMALE, contacts: [{type: EMAIL, value: \"jane@example.com\"}], addresses: [{type: RESIDENTIAL, line1: \"1 Raffles Place\", city: \"Singapore\", countryCode: \"SG\"}], activate: true}) { id customerNumber status displayName } }"}'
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
└── Customers/                # Customer (root), profiles, contacts, addresses, identifications, value objects, events
CustomerService.Application/
├── Common/
│   ├── Behaviors/            # MediatR pipeline: logging, validation
│   ├── Exceptions/           # Validation, NotFound, Conflict, DuplicateCustomer, Concurrency, Forbidden
│   ├── Interfaces/           # IRepository, IUnitOfWork, ITenantContext, ICurrentUser, ICustomerNumberGenerator, IAuditTrail
│   ├── Security/             # CustomerPermissions
│   ├── Models/               # PagedResult<T>
│   ├── Messaging/            # ICommand / IQuery / handler abstractions
│   └── Specifications/       # ISpecification<T>, Specification<T>
└── Features/Customers/
    ├── Common/               # CustomerDto, inputs, shared validation rules, ChangeCustomerHandlerBase
    ├── Specifications/       # CustomerSearchSpec, CustomerByNumberSpec, uniqueness specs
    ├── Duplicates/           # Duplicate detection and its dry-run query
    └── <Area>/               # Registration, Profile, Lifecycle, Contacts, Addresses, Identifications, Queries:
                              #   each command/query with its validator and sealed handler
CustomerService.Infrastructure/
├── Persistence/
│   ├── Configurations/       # EF Core mappings
│   ├── Converters/           # Strongly-typed ids, value objects, snake_case enums
│   ├── Migrations/
│   ├── Audit/                # AuditRecord, IAuditTrail reader
│   ├── Numbering/            # Per-tenant customer number counter
│   ├── Outbox/               # OutboxMessage, EventEnvelope (published event contract)
│   ├── Repositories/         # Repository<TAggregate, TId>, SpecificationEvaluator
│   └── CustomerDbContext.cs  # Unit of work, tenant filter, versioning, outbox, audit
└── Services/
CustomerService.Api/
├── Auth/                     # JWT validation, permission policies, tenant from token
└── GraphQL/                  # Query / Mutation, object and input types, error filter
```

## Domain model (DDD)

Requirements: [doc/insurance-customer-service-business-domain.md](doc/insurance-customer-service-business-domain.md). Decisions on its open points: [doc/customer-domain-decisions.md](doc/customer-domain-decisions.md).

`Customer` is the only aggregate. It is loaded and saved as a whole, and its profile, contacts, addresses and identifications change only through methods on it.

| Concept | Kind | Rules (invariants) |
|---|---|---|
| `Customer` | Aggregate root | Belongs to exactly one tenant. `Type` is `Individual` or `Corporate`, with exactly the matching profile. Has a `CustomerNumber`, unique in the tenant. Never deleted. |
| Lifecycle | `CustomerStatus` | `Registered` → `Activate` → `Active` → `Deactivate` (reason) → `Inactive` → `Reactivate` (reason) → `Active`. Activation needs a contact and an address (corporate: a `Registered` address), and an active customer keeps them. An inactive customer is read-only. |
| `IndividualProfile` | Value object | Name (first and last required), date of birth (not in the future, at most 130 years ago), gender, optional nationality. Changing the name or date of birth needs a reason. |
| `CorporateProfile` | Value object | Legal name, optional trading name, registration number + country (unique in the tenant), optional tax number and incorporation date. Changing the legal name, registration or tax number needs a reason. |
| `CustomerContact` | Child entity | Email or phone, normalized. At most 10; no duplicates; one primary per type. |
| `CustomerAddress` | Child entity | At most 10. Exactly one is primary whenever there are any. |
| `CustomerIdentification` | Child entity | Document type, number (normalized: upper-case, no separators), issuing country, expiry. One document belongs to one customer of a tenant. Changing or removing one needs a reason. The number is masked for callers without `customer:read_sensitive` and never logged or put in events. |
| `CustomerNumber` | Value object | `CUS-` + at least 8 digits, from a per-tenant counter: increasing, never reused, may have gaps. |

Insurance roles (policyholder, insured, beneficiary, payer, claimant) are not customer types: Policy and Claims hold them and reference `CustomerId`. `CustomerId` is never an Identity `UserId`.

Building blocks:

- **Strongly-typed ids** (`CustomerId`, `AddressId`, `ContactId`, `IdentificationId`) are UUIDv7, so new rows append to the end of indexes.
- **Value objects** validate on creation, so an invalid instance cannot exist. They compare by value (C# records).
- **Domain events** (`CustomerRegistered`, `CustomerActivated`, `CustomerDeactivated`, `CustomerProfileUpdated`, `CustomerContactUpdated`, `CustomerAddressUpdated`, `CustomerIdentificationUpdated`) carry the customer id, tenant and changed field names, never personal data.
- **Rule violations** throw `DomainException` with a stable `Code`, such as `customer.inactive`.
- **Time** is passed in (`DateTime utcNow`) and never read inside the domain, so domain tests are deterministic.

**Duplicate detection** runs before every registration, on exact matches within the tenant:

| Customer type | Definite: registration refused | Likely: caller must acknowledge |
|---|---|---|
| Individual | Same identification (type, number, issuing country) | Same first + last name + date of birth; same email; same phone |
| Corporate | Same registration number + country | Same legal name; same tax number; same email; same phone |

Acknowledged matches are recorded in the `CustomerRegistered` event and audit trail. `potentialDuplicateCustomers` runs the check without registering.

**Audit trail.** Every domain event also becomes an `audit_records` row in the same transaction: action, actor (the token's `sub`), reason, changed field names and the event data. Values are not copied, so personal data is not duplicated.

**Published events.** `outbox_messages.payload` holds the versioned envelope other services will receive:

```json
{ "eventId": "…", "eventType": "CustomerRegistered", "schemaVersion": 1, "occurredAt": "2026-12-14T10:00:00Z",
  "tenantId": "…", "data": { "customerId": "…", "customerNumber": "CUS-00000001", "customerType": "Individual", "acknowledgedDuplicateOf": [] } }
```

Free-text reasons stay in the audit trail and are not published. Delivery will be at least once: consumers deduplicate by `eventId`.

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
    public CustomerSearchSpec(CustomerSearchCriteria criteria, int page, int pageSize)
    {
        if (criteria.Type is { } type) Where(c => c.Type == type);   // Where() calls are combined with AND
        if (criteria.Email is { } email)
            Where(c => c.Contacts.Any(x => x.Type == ContactType.Email && x.Value == email));
        if (criteria.Status is { } s) Where(c => c.Status == s);
        // … customer number, name, phone, identification number

        AddOrderBy(c => c.DisplayName);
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
customers ──┬── individual_profiles        (0..1; individuals)
            ├── corporate_profiles         (0..1; corporate customers)
            ├──< customer_contacts
            ├──< customer_addresses
            └──< customer_identifications  (all owned by the customer; cascade delete)
customer_number_sequences                  last customer number issued, per tenant
audit_records                              one row per domain event
outbox_messages                            domain events waiting to be published
```

| Table | Notes |
|---|---|
| `customers` | Type, status, `customer_number` (unique per tenant, `ux_customers_tenant_id_customer_number`) and `display_name` (full or legal name, kept for sorting and search; indexed with `tenant_id`). |
| `individual_profiles` / `corporate_profiles` | One profile table per customer type, so neither type carries the other's nullable columns. `corporate_profiles` has a copy of `tenant_id` for the unique registration number index (`ux_corporate_profiles_tenant_id_registration`). |
| `customer_contacts` | Normalized value; indexed by value for search and duplicate detection. |
| `customer_addresses` | One row per address. Its `PostalAddress` columns are stored in the same row. |
| `customer_identifications` | Copy of `tenant_id` for the unique document index (`ux_customer_identifications_tenant_id_document`). |
| `customer_number_sequences` | Incremented by one atomic upsert per registration, outside the registration transaction. |
| `audit_records` | Tenant-filtered like customers. Written, never updated by the service. |
| `outbox_messages` | The published event envelope, written in the same transaction as the change (transactional outbox). |

How the code maps onto the tables:

- **Shadow columns.** Aggregate roots get three columns that are kept out of the domain model: `created_at`, `updated_at` and `version`.
- **`version` is the optimistic-concurrency token for the whole aggregate.** It is bumped on every save that changes the aggregate, including a change to an address row only. Two concurrent edits of the same customer therefore fail, and the API returns `CONCURRENCY_CONFLICT`.
- **Enums** are stored as snake_case `text` (`active`, `residential`) with `CHECK` constraints, not Postgres `ENUM` types, so adding a value is a simple migration.
- **Uniqueness races.** Two requests claiming the same identification or registration number at the same moment can both pass the application check. The unique index then rejects the second, which is reported as `CONFLICT` (`customer.identification_taken`, `customer.registration_number_taken`), not as a server error.
- **The `CustomerDomainModel` migration converts existing data.** Each existing customer becomes an individual with a profile, its email and phone as primary contacts, a customer number in creation order per tenant, and `deactivated` → `inactive`. Its `Down` refuses to run once corporate customers exist.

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
| `customer(id)` / `customerByNumber(customerNumber)` | `customer:read` | The customer, or `null` if this tenant has none. |
| `customers(customerNumber, type, name, email, phone, identificationNumber, status, page = 1, pageSize = 20)` | `customer:read` | A page of customers sorted by display name. `name` matches part of the full, legal or trading name; the others match exactly. `identificationNumber` also needs `customer:read_sensitive`. `pageSize` is at most 100. |
| `allCustomers(status)` | `customer:read` | Every customer of the tenant with full details. Not paged: for large tenants use `customers`. |
| `potentialDuplicateCustomers(individual \| corporate)` | `customer:create` | Duplicate detection without registering. Takes a registration input. |
| `registerIndividualCustomer(input)` / `registerCorporateCustomer(input)` | `customer:create` | Creates a customer with optional contacts, addresses (first is primary) and identifications. `REGISTERED` unless `activate: true`. `acknowledgePotentialDuplicates: true` registers despite likely matches. |
| `updateIndividualProfile(input)` / `updateCorporateProfile(input)` | `customer:update` | Replaces the profile. `reason` is required for name, birth date, registration or tax number changes. |
| `activateCustomer(input)` | `customer:update` | `REGISTERED` → `ACTIVE`. |
| `deactivateCustomer(input: {customerId, reason})` / `reactivateCustomer(input: {customerId, reason})` | `customer:deactivate` | → `INACTIVE` / `INACTIVE` → `ACTIVE`. |
| `addCustomerContact` / `updateCustomerContact` / `removeCustomerContact` / `setPrimaryCustomerContact` | `customer:update` | Emails and phones. |
| `addCustomerAddress` / `updateCustomerAddress` / `removeCustomerAddress` / `setPrimaryCustomerAddress` | `customer:update` | `makePrimary: true` makes a new address primary. |
| `addCustomerIdentification` / `updateCustomerIdentification` / `removeCustomerIdentification` | `customer:update` | Update and remove need a `reason`. |

Every mutation returns the customer as it is after the change. Field-level rules on `Customer`:

- `identifications.number` needs `customer:read_sensitive`; everyone else uses `maskedNumber` (`*****567D`).
- `auditTrail(page, pageSize)` needs `audit:read`: who changed what, when and why, newest first.

**Federation.** `Customer` is an entity with `@key(fields: "id")`. Another subgraph can return a `Customer` by id, and the gateway resolves its other fields here through `_entities`. Reading any `Customer` field requires `customer:read`, including through `_entities`.

**Errors** come back in `errors[0].extensions.code`:

| Code | Meaning |
|---|---|
| `AUTH_NOT_AUTHENTICATED` | No token, or the token is invalid or expired. |
| `AUTH_NOT_AUTHORIZED` | The token lacks the permission or the `tenant_id` claim. |
| `VALIDATION_ERROR` | Malformed input. `extensions.errors` lists `{ property, messages }`. |
| `DOMAIN_ERROR` | A business rule was violated. `extensions.reason` holds the rule, e.g. `customer.inactive`, `customer.activation_requirements_not_met`, `customer.reason_required`, `customer.phone_invalid`. |
| `NOT_FOUND` | A mutation targeted a customer this tenant does not have. |
| `POTENTIAL_DUPLICATE` | Registration found likely duplicates. `extensions.matches` lists `{ customerId, customerNumber, type, status, isDefinite, reasons }`. Review, then resubmit with `acknowledgePotentialDuplicates: true`. |
| `DUPLICATE_CUSTOMER` | The identification or registration number already belongs to another customer. Cannot be overridden. |
| `CONFLICT` | `extensions.reason` is `customer.identification_taken` or `customer.registration_number_taken`. |
| `CONCURRENCY_CONFLICT` | Someone else changed the customer at the same time. Reload and retry. |

### Authentication

JWT bearer tokens issued by **`insurance-identity-service`**, checked locally with Identity's public signing keys. This service never signs anyone in, shares no secret with Identity, and does not call Identity per request. All of it is in [Program.cs](src/CustomerService.Api/Program.cs) (`AddJwtBearer`).

```
client ──login──► Identity (/graphql)                     → access token (JWT, RS256, kid)
client ──Bearer──► Customer ──(first request, cached)──► {Jwt:Authority}/.well-known/openid-configuration
                                                     └──► jwks_uri  (public keys)
                   Customer checks signature, issuer, audience, expiry → claims → permission policies
```

- **Keys come from Identity.** On first use, and when a token carries an unknown key id, the handler downloads discovery and the JWKS from `Jwt:Authority`. Identity can rotate its key without any change here.
- **What is checked:** RS256 signature, `iss` = `Jwt:Issuer`, `aud` = `Jwt:Audience`, expiry (30 s clock skew). Anything else returns `AUTH_NOT_AUTHENTICATED`.
- **`Authority` vs `Issuer`:** `Authority` is the URL this service uses to *reach* Identity (localhost, a Docker or internal host name). `Issuer` is the `iss` written *in* the token. They may differ.
- **Claims used:** `sub` (the actor in the audit trail), `tenant_id` (whose customers are visible) and `permission` (one claim per permission), checked by one policy per permission. Missing permission returns `AUTH_NOT_AUTHORIZED`.
- **Trade-off:** a token stays valid until it expires (Identity issues 15-minute tokens), even after logout or a permission change.

| Setting | Where | Value |
|---|---|---|
| `Jwt:Authority` | `appsettings.Development.json` | URL of Identity as seen from this service |
| | `docker-compose.yml` | `http://host.docker.internal:5007`, override with `IDENTITY_AUTHORITY` |
| `Jwt:Issuer`, `Jwt:Audience` | `appsettings.json` | `insurance-identity-service`, `insurance-platform` |
| `Jwt:RequireHttpsMetadata` | `appsettings.Development.json` | `false` only for plain-HTTP Identity (local dev, internal network). Default `true`. |

## Tests

```bash
dotnet test                                # Docker must be running (integration tests use Testcontainers)
```

- **Unit tests** cover the domain (lifecycle, profiles, contacts, addresses, identifications, customer numbers), registration with duplicate detection (NSubstitute), specifications evaluated in memory, validators, and the architecture rules.
- **Integration tests** start their own throwaway Postgres container and apply the real migrations. They do not use the compose database.
  - `GenericRepositoryTests` covers persistence: both customer types round trip, customer numbers (sequential, concurrent), the outbox envelope (no personal data), the audit trail, tenant isolation, version bumps on child-only changes, concurrency, the unique indexes, search and duplicate detection in SQL.
  - `MigrationTests` applies the first migration, inserts customers in the old schema, upgrades, and checks the backfill; it also reverts the migration.
  - `CustomerGraphQLTests` drives the real API with RS256 tokens: registration of both types, lifecycle, reasons, contacts, identification masking, duplicates, audit trail, search, the error codes, tenant isolation, permissions, federation (`_service` and `_entities`), and authentication. A fake Identity (`FakeIdentityService`) serves discovery and JWKS through the JWT handler's HTTP channel, so the real key download runs. Tokens signed with an unknown key or a shared secret, tampered, expired, or from another issuer or audience are rejected.

CI/CD (`.github/workflows/ci-cd.yml`) builds and runs both test projects on every push and pull request to `main`. On `main` it then deploys to the dev environment on AWS: see [deploy/DEPLOYMENT.md](deploy/DEPLOYMENT.md).

## Before production

- **Customer self-service is not scoped.** In Identity's RBAC catalog the `CUSTOMER` role holds `customer:read`, so a signed-in end customer can currently read every customer in their tenant. Before exposing this to end customers, link a customer to its Identity user and restrict `CUSTOMER` callers to their own record.
- **The outbox has no publisher.** Events are stored in `outbox_messages`, but nothing sends them to SNS yet.
- **Personal data.** Names, dates of birth, emails, phones, addresses and identification numbers are stored in plain columns. Decide on column encryption (at least for identification numbers), audit retention and the right to erasure (anonymisation) before real data arrives.
- **`customer:read_sensitive` is not in Identity's RBAC catalog yet.** Until it is added there and granted to a role, nobody sees full identification numbers or can search by them (except local development with `Auth:Disabled`).
- **Gateway schema.** After this service's schema changes, run `make sync` in `insurance-graphql-gateway` so the supergraph picks it up.
