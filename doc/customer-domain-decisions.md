# Customer Service: implementation decisions (P0)

> Companion to [insurance-customer-service-business-domain.md](insurance-customer-service-business-domain.md).
> It records how P0 was implemented and the choices made for the open points in its section 14.
> Each choice is a default that can be changed. Each one says where it lives in the code.

## P0 scope and where it lives

| P0 item | Implementation |
|---|---|
| Individual and corporate registration | `registerIndividualCustomer`, `registerCorporateCustomer`. `Customer.RegisterIndividual` / `RegisterCorporate` |
| Profile retrieval and update | `customer`, `customerByNumber`, `updateIndividualProfile`, `updateCorporateProfile` |
| Identification management | `add/update/removeCustomerIdentification`. `CustomerIdentification` |
| Contact management | `add/update/remove/setPrimaryCustomerContact`. `CustomerContact` |
| Address management | `add/update/remove/setPrimaryCustomerAddress`. `CustomerAddress` |
| Registered / Active / Inactive lifecycle | `activateCustomer`, `deactivateCustomer`, `reactivateCustomer`. `Customer.Activate` / `Deactivate` / `Reactivate` |
| Customer search | `customers(...)`. `CustomerSearchSpec` |
| Basic duplicate detection | `CustomerDuplicateDetector`, `potentialDuplicateCustomers` |
| Tenant isolation | EF Core global query filters on `customers` and `audit_records`, plus tenant-scoped unique indexes |
| Audit trail | `audit_records`, written from domain events in the same transaction. `Customer.auditTrail` |
| Domain events and transactional outbox | `outbox_messages` with a versioned envelope (`EventEnvelope`) |

Not done in P0 (the doc places them in P1 and later): linking a customer to an Identity user, customer relationships, a merge workflow, document storage, and a publisher that sends outbox rows to SNS.

## Decisions on the open points

### Required fields

| Customer type | Required | Optional |
|---|---|---|
| Individual | first name, last name, date of birth, gender (`UNSPECIFIED` allowed) | middle name, nationality |
| Corporate | legal name, registration number, registration country | trading name, tax identification number, incorporation date |

Contacts, addresses and identifications are optional at registration. Activation requires them, as described below.

### Customer number

- Format `CUS-` followed by at least 8 digits, for example `CUS-00000042`.
- Unique within the tenant, and never reused.
- Issued from a per-tenant counter (`customer_number_sequences`). Numbers increase, but there can be gaps: a registration that fails after taking a number does not give it back.

### One customer, several tenants?

No. A customer belongs to exactly one tenant. If the same person deals with two tenants, each tenant has its own customer record with its own `CustomerId`.

### Duplicate matching

Matching uses exact values after normalization: lower-case emails, E.164 phone numbers, document numbers in upper case without separators. Names are compared without regard to case. There is no fuzzy matching in P0.

| Kind of match | Rules | Outcome |
|---|---|---|
| Definite | Same identification (type + number + issuing country). Same corporate registration number + country. | Registration is refused with `DUPLICATE_CUSTOMER`. The database also enforces both rules with unique indexes. |
| Likely (individual) | Same first + last name + date of birth. Same email. Same phone. | Registration is refused with `POTENTIAL_DUPLICATE` and the list of matches. |
| Likely (corporate) | Same legal name. Same tax number. Same email. Same phone. | Same as for individuals. |

Manual review of likely matches:

- The caller reviews the matches, then resubmits with `acknowledgePotentialDuplicates: true`.
- The acknowledged customer ids are recorded in the `CustomerRegistered` event and in the audit trail.
- A merge workflow is P1.

### Reactivation

Reactivation is allowed, as an explicit rule:

- It goes from `Inactive` to `Active` only.
- It needs a reason.
- It needs the `customer:deactivate` permission.
- The customer must still meet the activation requirements.

### Activation requirements

These are not in the source doc; they were added so that `Active` means "usable":

- An active customer must have at least one contact and at least one address.
- A corporate customer must also have an address of type `Registered`.
- The domain prevents removing these while the customer is active.

### Identification documents

- Customer Service stores only the document's details: type, number, issuing country and expiry date.
- Scans and files are not stored here; a document service can own them later (P1 "document references").
- The full number is shown only to callers with `customer:read_sensitive`; everyone else sees `maskedNumber`.
- Searching by identification number needs the same permission.
- The number is never logged and never put in events.

### Customer and user

- `CustomerId` and Identity's `UserId` are independent, and there is no link between them yet (P1).
- The audit trail records the acting `UserId` (the token's `sub`) as `actorId`.

### Audit retention and masking

- Audit records hold field names, ids, the reason and the actor. They hold no field values, so the audit trail adds no new copies of personal data.
- Audit records are kept indefinitely for now. A retention period still needs to be agreed with compliance.
- Events contain no personal data and no free-text reasons. Reasons stay in the audit trail.
- Reading the audit trail needs `audit:read`.

### Aggregate boundaries and concurrency

- `Customer` is one aggregate with all of its children: profile, contacts, addresses and identifications.
- Every invariant above involves the customer and its children together, for example "an active customer keeps a contact" or "one primary address".
- A single `version` column guards the whole aggregate: concurrent edits of the same customer fail with `CONCURRENCY_CONFLICT`.
- The one cross-customer rule, document uniqueness within a tenant, is a check in the application backed by a unique index.

### GraphQL contract and events

- **GraphQL contract.** The mutations are listed in the README.
  - This change is a breaking change from the previous schema: `registerCustomer`, `updateCustomerPersonalDetails` and `updateCustomerContactDetails` were removed, and `email` / `phoneNumber` moved into `contacts`.
  - No client used the old operations.
- **Events.** The event contract is `schemaVersion: 1`, with the envelope `{ eventId, eventType, schemaVersion, occurredAt, tenantId, data }`. The event types are:
  - `CustomerRegistered`
  - `CustomerActivated`
  - `CustomerDeactivated`
  - `CustomerProfileUpdated`
  - `CustomerContactUpdated`
  - `CustomerAddressUpdated`
  - `CustomerIdentificationUpdated`

  Consumers must deduplicate by `eventId`.

## Follow-ups outside this repository

- **Identity:** add `customer:read_sensitive` to the RBAC catalog and grant it to the roles that need full identification numbers.
- **Gateway:** run `make sync` after deploying, so the supergraph has the new schema.
- **Platform:** build the outbox publisher that sends events to SNS.
