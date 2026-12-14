# Insurance Customer Service --- Business Domain Design

> **Document status:** Baseline domain design\
> **Project:** Insurance Platform\
> **Service:** `insurance-customer-service`\
> **Runtime / API direction:** .NET 8, GraphQL subgraph (HotChocolate),
> Apollo Router / Federation\
> **Architecture:** Microservices, multi-repository\
> **Last updated:** 2026-12-14

------------------------------------------------------------------------

## 1. Purpose

Insurance Customer Service owns the insurance customer master data and
the customer lifecycle.

Its responsibility is to maintain reliable, reusable customer profiles
that can be referenced by other insurance domains, such as Product,
Policy, Underwriting, and Claims.

The service is not an authentication or authorization service.
Authentication identities and credentials belong to **Identity
Service**. Customer Service owns the business identity and profile of a
person or organization in the insurance platform.

### Core responsibility

-   Register and maintain individual and corporate customer profiles.
-   Manage customer contact information and addresses.
-   Assign and maintain a stable `CustomerId` and customer number.
-   Manage the customer lifecycle.
-   Search customers and support duplicate detection.
-   Record auditable changes to customer information.
-   Publish customer domain events for downstream services.
-   Enforce tenant isolation.

------------------------------------------------------------------------

## 2. Domain boundaries and ownership

### 2.1 Customer Service owns

  -----------------------------------------------------------------------
  Capability                          Responsibility
  ----------------------------------- -----------------------------------
  Customer registration               Create an individual or corporate
                                      customer

  Customer profile                    Maintain business profile
                                      attributes

  Identification                      Maintain customer identification
                                      details

  Contact information                 Email addresses and phone numbers

  Addresses                           Residential, mailing, registered,
                                      and other address types

  Customer lifecycle                  Registered, Active, and Inactive
                                      states

  Customer search                     Search and retrieve customer
                                      records

  Duplicate detection                 Detect likely duplicate customer
                                      registrations

  Audit                               Track important customer data
                                      changes

  Tenant isolation                    Scope customer data to its tenant

  Domain events                       Publish customer lifecycle and
                                      profile events
  -----------------------------------------------------------------------

### 2.2 Customer Service does not own

  Capability                                         Owning service / domain
  -------------------------------------------------- --------------------------
  Login, password, sessions, authentication tokens   Identity Service
  Roles and permissions                              Identity Service
  Product and plan definitions                       Product Service
  Policy contract and policy lifecycle               Policy Service
  Risk assessment and acceptance decisions           Underwriting domain
  Claim submission and settlement                    Claims Service
  Payment collection and accounting                  Payment / Billing domain

### 2.3 Customer versus Identity

A `User` and a `Customer` are different business concepts.

-   `UserId` identifies an authentication identity managed by Identity
    Service.
-   `CustomerId` identifies a customer record managed by Customer
    Service.
-   A user may be linked to a customer, but the identifiers must remain
    independent.
-   Not every customer must have a login account.
-   A user account may access or manage customer information subject to
    authorization rules.

Do not use `UserId` as the primary key of a customer.

### 2.4 Customer versus insurance roles

The following are contextual roles in insurance processes, not customer
types:

-   Applicant
-   Policyholder
-   Insured
-   Beneficiary
-   Payer
-   Claimant

For example, the same person may be a policyholder on one policy and a
beneficiary on another. These roles should be represented in the
relevant Policy or Claims context, referencing `CustomerId`.

------------------------------------------------------------------------

## 3. Customer types

The initial domain supports two customer types:

### 3.1 Individual

A natural person who has a business relationship with the insurer.

Potential profile attributes:

-   Given name and family name
-   Date of birth
-   Gender, where legally and operationally applicable
-   Nationality
-   Identification documents
-   Contact information
-   Addresses

### 3.2 Corporate

A legal entity or organization that has a business relationship with the
insurer.

Potential profile attributes:

-   Registered legal name
-   Trading name
-   Business registration number
-   Tax identification number
-   Incorporation / registration date
-   Registered address
-   Contact information
-   Authorized representatives (subject to scope)

Individual and Corporate should be modeled as explicit customer types.
Their type-specific attributes should not be mixed into one unstructured
collection of nullable fields without a clear domain reason.

------------------------------------------------------------------------

## 4. Customer lifecycle

The baseline lifecycle contains three states:

  -----------------------------------------------------------------------
  State                               Meaning
  ----------------------------------- -----------------------------------
  `Registered`                        Customer record has been created
                                      and passed registration validation

  `Active`                            Customer is active and can be used
                                      in applicable business processes

  `Inactive`                          Customer has been deactivated and
                                      is not available for new use cases
                                      that require an active customer
  -----------------------------------------------------------------------

### 4.1 Typical transitions

``` text
Registration
    |
    v
 Registered
    |
    | Activate
    v
  Active
    |
    | Deactivate
    v
 Inactive
```

The exact transition policy should be enforced in the domain layer
rather than being implemented as arbitrary status updates.

### 4.2 Deactivation rules

-   Deactivation must be auditable and include a reason where required.
-   Deactivation is not a hard delete.
-   Deactivation must not automatically cancel existing policies.
-   Existing Policy and Claims records must remain historically
    referentially valid.
-   Whether an inactive customer can be reactivated should be an
    explicit business rule.

------------------------------------------------------------------------

## 5. Core business workflows

### 5.1 Customer registration

1.  A caller submits an individual or corporate customer registration
    request.
2.  The service validates required fields and business invariants.
3.  The service performs duplicate detection using configured matching
    criteria.
4.  If registration is valid, the service creates a new `CustomerId` and
    customer number.
5.  The customer record is persisted.
6.  A `CustomerRegistered` domain event is recorded and published
    through the event publishing mechanism.

Important considerations:

-   Duplicate detection should not rely only on email address.
-   Matching criteria differ between individual and corporate customers.
-   A suspected duplicate may require manual review rather than an
    automatic rejection.
-   Registration and event publication should be reliable; use the
    Outbox pattern.

### 5.2 Update customer profile

1.  Caller retrieves the customer.
2.  Caller submits the intended profile changes.
3.  The service checks the customer's current state and validates the
    changes.
4.  The service records an audit trail.
5.  The service persists the changes.
6.  The service publishes an appropriate profile-updated event.

Changes to high-impact attributes, such as legal name or identification
details, should have stronger audit requirements than ordinary contact
updates.

### 5.3 Deactivate customer

1.  Caller requests deactivation with a reason.
2.  The service verifies that the transition is allowed.
3.  The service records who performed the action, when, and why.
4.  The customer status changes to `Inactive`.
5.  The service publishes `CustomerDeactivated`.

Deactivation does not delete the customer and does not implicitly change
policies or claims.

### 5.4 Search customer

The service supports lookup and search for authorized consumers and
operational users.

Typical search criteria:

-   Customer number
-   Customer type
-   Full or partial name
-   Email
-   Phone number
-   Identification number, subject to access control
-   Lifecycle status

Search must be tenant-scoped and must avoid exposing sensitive personal
data to callers without the appropriate permissions.

------------------------------------------------------------------------

## 6. Domain concepts and preliminary model

The following is a conceptual model, not a finalized aggregate or
relational schema.

  -----------------------------------------------------------------------
  Concept                             Description
  ----------------------------------- -----------------------------------
  Customer                            The central business identity of an
                                      individual or corporate customer

  CustomerId                          Stable identifier for a customer

  CustomerNumber                      Human-readable business reference

  CustomerType                        Individual or Corporate

  CustomerStatus                      Registered, Active, or Inactive

  Identification                      An identification record associated
                                      with a customer

  Contact                             Email, phone, or another supported
                                      contact method

  Address                             A typed postal or physical address

  AuditRecord                         Evidence of an important business
                                      data change

  CustomerUserLink                    Optional association between a
                                      Customer and an Identity User
  -----------------------------------------------------------------------

### Preliminary relationship

``` text
Customer
  |
  +-- Individual profile OR Corporate profile
  |
  +-- Identification(s)
  |
  +-- Contact(s)
  |
  +-- Address(es)
  |
  +-- Audit history

Identity User
  |
  +-- optional link to Customer through an explicit association
```

The aggregate boundaries and ownership of child entities must be
finalized through invariant analysis. Do not assume every one-to-many
relationship must be inside one aggregate.

------------------------------------------------------------------------

## 7. Domain invariants and business rules

The domain layer should enforce at least the following rules:

1.  A customer must have a valid customer type.
2.  A customer must have a stable `CustomerId`.
3.  A customer number must be unique within its defined business scope
    (for example, tenant).
4.  Individual customers must satisfy the required individual-profile
    fields.
5.  Corporate customers must satisfy the required corporate-profile
    fields.
6.  A customer status transition must be valid.
7.  An inactive customer must not be silently treated as active.
8.  Customer data must be isolated by tenant.
9.  Customer records must not be hard-deleted as part of ordinary
    lifecycle operations.
10. Important profile changes and lifecycle transitions must be
    auditable.
11. `CustomerId` and `UserId` must remain separate identifiers.
12. Insurance roles such as Policyholder and Beneficiary must not be
    modeled as customer types.

These are baseline rules. Exact required fields, uniqueness scope, and
reactivation policy must be confirmed against the product and operating
model.

------------------------------------------------------------------------

## 8. Integration with other services

### 8.1 Identity Service

Purpose:

-   Optionally associate an authentication user with a customer.
-   Use Identity Service for authentication and user identity.
-   Keep customer profile ownership in Customer Service.

Do not copy password hashes, session data, or authentication credentials
into Customer Service.

### 8.2 Product Service

Product Service owns insurance product definitions. Customer Service
does not own product eligibility or product configuration.

A sales or quotation workflow may use customer information together with
Product Service data to determine which products can be offered.

### 8.3 Policy Service

Policy Service references `CustomerId` for parties involved in a policy.

Policy Service should retain the relevant policy-time customer
information or snapshot required for contractual and historical
purposes. It must not depend on Customer Service returning today's
profile as the only source of historical policy data.

### 8.4 Underwriting domain

Underwriting consumes relevant customer information to assess risk. Risk
decisions and underwriting outcomes belong to the Underwriting domain,
not Customer Service.

### 8.5 Claims Service

Claims references customers and policy parties using stable identifiers.
Claim-specific roles and claim lifecycle remain within Claims.

### 8.6 Data ownership rule

Customer Service is the source of truth for the current customer master
profile. Other services should store references and, where needed,
immutable or purpose-specific snapshots rather than directly modifying
Customer Service's database.

------------------------------------------------------------------------

## 9. Domain events and reliable publishing

Candidate events:

  -----------------------------------------------------------------------
  Event                               When it is emitted
  ----------------------------------- -----------------------------------
  `CustomerRegistered`                A customer is successfully
                                      registered

  `CustomerActivated`                 A customer becomes active

  `CustomerDeactivated`               A customer becomes inactive

  `CustomerProfileUpdated`            Relevant customer profile data
                                      changes

  `CustomerContactUpdated`            Contact information changes, if a
                                      separate event is useful

  `CustomerAddressUpdated`            Address information changes, if a
                                      separate event is useful
  -----------------------------------------------------------------------

Event design guidelines:

-   Events describe facts that have already happened.
-   Include stable identifiers such as `CustomerId` and tenant context.
-   Include event ID, event type, occurred-at timestamp, and schema
    version.
-   Avoid publishing unnecessary sensitive personal data.
-   Consumers must be idempotent.
-   Use a transactional Outbox to avoid committing database changes
    while losing the corresponding event.
-   Assume at-least-once delivery and design consumers accordingly.

Example conceptual event:

``` json
{
  "eventId": "unique-event-id",
  "eventType": "CustomerRegistered",
  "schemaVersion": 1,
  "occurredAt": "2026-12-14T10:00:00Z",
  "tenantId": "tenant-id",
  "data": {
    "customerId": "customer-id",
    "customerNumber": "customer-number",
    "customerType": "Individual"
  }
}
```

This is illustrative only; the production event contract should be
versioned and agreed with consumers.

------------------------------------------------------------------------

## 10. Security, privacy, and audit

Customer data can contain personally identifiable information (PII). The
service should apply:

-   Tenant-level data isolation.
-   Authentication through the platform's Identity / Gateway
    architecture.
-   Authorization at the operation and data level.
-   Least-privilege access to identification details.
-   Encryption in transit and at rest.
-   Masking of sensitive fields in logs and GraphQL responses where
    appropriate.
-   Audit records for sensitive profile changes and lifecycle actions.
-   Data retention and deletion policies consistent with applicable law
    and contractual obligations.

Do not log full identification numbers, credentials, or unnecessary
personal data.

------------------------------------------------------------------------

## 11. MVP scope and roadmap

### P0 --- Core customer master

-   Individual customer registration.
-   Corporate customer registration.
-   Customer profile retrieval and update.
-   Identification management.
-   Contact management.
-   Address management.
-   `Registered`, `Active`, and `Inactive` lifecycle.
-   Customer search.
-   Basic duplicate detection.
-   Tenant isolation.
-   Audit trail.
-   Domain events and transactional Outbox.

### P1 --- Extended customer capabilities

-   Customer-to-Identity user linking.
-   Customer relationships (for example, family or corporate
    relationships).
-   Customer merge / duplicate resolution workflow.
-   Document metadata and document references.
-   More advanced search and matching.

### P2 --- Compliance and customer intelligence

-   KYC / AML workflow integration.
-   Customer segmentation.
-   Enhanced identity verification.
-   More advanced data quality and matching rules.

KYC / AML decisions should be owned by an appropriate compliance
capability or service, even if Customer Service stores relevant status
or references.

------------------------------------------------------------------------

## 12. Technical architecture baseline

The implementation direction for the platform is:

-   **Language / runtime:** .NET 8
-   **API:** GraphQL using HotChocolate
-   **API composition:** Apollo Router / GraphQL Federation
-   **Service ownership:** Customer Service owns its GraphQL subgraph,
    application logic, domain logic, and persistence.
-   **Repository:** `insurance-customer-service`
-   **Architecture style:** Clean Architecture with Domain-Driven Design
-   **Persistence:** Service-owned database; no direct cross-service
    database access
-   **Messaging:** AWS SNS for platform event distribution, with a
    transactional Outbox at the service boundary
-   **Deployment direction:** AWS, EC2-based compute, CDK infrastructure
    as code, region `ap-southeast-1`

Conceptual request path:

``` text
Client
  |
  v
Apollo Router / API Gateway
  |
  v
Customer GraphQL Subgraph
  |
  v
Application Layer
  |
  v
Domain Layer
  |
  v
Infrastructure / Customer Database
```

The exact database engine, table design, aggregate boundaries, GraphQL
types, and deployment topology should follow the implementation
decisions in the service repository.

------------------------------------------------------------------------

## 13. Key design decisions to preserve

1.  Customer Service owns customer business profiles; Identity Service
    owns authentication identities.
2.  `CustomerId` and `UserId` are independent.
3.  Customer types are Individual and Corporate.
4.  Applicant, Policyholder, Insured, Beneficiary, Payer, and Claimant
    are contextual roles, not customer types.
5.  Customer Service is the source of truth for the current customer
    master profile.
6.  Other services reference `CustomerId` and maintain appropriate
    historical snapshots.
7.  Customer deactivation is not hard deletion.
8.  Deactivation does not automatically cancel existing policies.
9.  Sensitive profile changes require auditability.
10. Cross-service integration must not use direct database access.
11. Domain events should be published reliably through an Outbox-based
    approach.

------------------------------------------------------------------------

## 14. Open decisions before treating this as a final domain specification

The following details require confirmation from the actual business
requirements and implementation:

-   Exact required fields for Individual and Corporate customers.
-   Customer number format and uniqueness scope.
-   Whether one customer can belong to multiple tenants.
-   Duplicate matching thresholds and manual-review behavior.
-   Whether reactivation from `Inactive` is allowed.
-   Whether identification documents are stored in Customer Service or
    in a separate document service.
-   Customer-to-user relationship cardinality and authorization rules.
-   Exact audit retention and PII masking policies.
-   Final aggregate boundaries and concurrency invariants.
-   Final GraphQL contract and domain event schemas.

------------------------------------------------------------------------

## 15. Definition of done

Customer Service domain design is ready for implementation review when:

-   [ ] Individual and Corporate customer requirements are explicit.
-   [ ] Customer lifecycle and allowed transitions are agreed.
-   [ ] Customer versus Identity responsibilities are clear.
-   [ ] Insurance contextual roles are assigned to the appropriate
    domains.
-   [ ] Aggregate boundaries and invariants are documented.
-   [ ] Persistence model supports tenant isolation and audit.
-   [ ] GraphQL operations and authorization rules are specified.
-   [ ] Integration contracts and event schemas are versioned.
-   [ ] Duplicate detection behavior is defined.
-   [ ] Historical references and deactivation behavior are understood
    by Policy and Claims consumers.

------------------------------------------------------------------------

**Document note:** This file consolidates the Customer Service domain
decisions available from the project discussion. Items explicitly marked
as open decisions or illustrative examples should not be treated as
finalized business requirements.
