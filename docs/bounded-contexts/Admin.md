# Admin Bounded Context

The Admin bounded context manages the core tour operations business for ViajantesTurismo, including tour operations
management, customer relationship management, and booking lifecycle.

## Context Overview

**Domain:** Tour Operations & Customer Management
**Teams:** Operations, Sales, Customer Service
**Primary Users:** Tour operators, booking agents, customer service representatives

## Responsibilities

- **Tour Operations Management** — Define and maintain cycling tour offerings with schedules, pricing, and capacity
- **Customer Relationship Management** — Maintain comprehensive customer profiles and preferences
- **Booking Lifecycle** — Handle reservations from creation through confirmation, payment, and completion
- **Payment Tracking** — Run the approved financial workflow (schedules, receipts, allocations, refunds) of each booking

## Bounded Context Map

### Upstream Dependencies

None (Admin is a core context)

### Downstream Consumers

- **Catalog** — Consumes selected tour operation facts for public website presentation
- **Operations** (future) — Consumes confirmed bookings for logistics planning
- **Accounting** (future) — Consumes payment records for financial reporting

### Integration Events Published

- `AdminTourCreatedIntegrationEvent` — durable Catalog draft creation.
- `AdminTourRetiredIntegrationEvent` — durable Catalog withdrawal of a retired tour.

### Integration Events Consumed

- `CatalogTourRetirementAppliedIntegrationEvent` — Catalog confirms the withdrawal; the Admin worker records it on the tour.
- `BrandingSettingsChangedIntegrationEvent` — the Admin worker applies the Branding settings to its local projection.

The [generated event and message flow map](../architecture/generated-event-message-flow-map.md) is the
current source-derived contract, producer, consumer, and handler inventory. Future event families stay
out of this current-contract list until implemented.

## Aggregates

For detailed aggregate documentation (invariants, commands, events), see
[domain/AGGREGATES.md](../domain/AGGREGATES.md#admin-bounded-context).

**Tour Aggregate:**

- Root: `Tour`
- Entities: `Booking`, `BookingCustomer`, and the protected `BookingFinancialHistory` of each booking
- Value Objects: `TourSchedule`, `TourPricing`, `TourCapacity`, `Discount`

**Customer Aggregate:**

- Root: `Customer`
- Entities: None (self-contained)
- Value Objects: `PersonalInfo`, `ContactInfo`, SharedKernel `PostalAddress`, `PhysicalInfo`, `IdentificationInfo`,
  `MedicalInfo`, `EmergencyContact`, `AccommodationPreferences`, `Occupation`

## Application Services

Admin application slices own tour, booking/payment, customer/import, and document workflows. Their
source folders and the [generated endpoint route map](../architecture/generated-endpoint-route-map.md)
are the current inventories; this bounded-context page documents responsibilities rather than
duplicating every command, query, or endpoint type.

## Domain Validation

See [DOMAIN_VALIDATION.md](../DOMAIN_VALIDATION.md) for patterns and [domain/AGGREGATES.md](../domain/AGGREGATES.md)
for specific invariants.

**Key Patterns:**

- Factory methods with `Result<T>` return types
- Application-level uniqueness checks (Tour identifier, Customer email)
- Aggregate boundary enforcement (Bookings only via Tour)
- State machine validation (Booking status transitions)

## Infrastructure

### Persistence

- **Database:** PostgreSQL (Entity Framework Core via Npgsql)
- **Stores:** `ITourStore`, `ICustomerStore`, `IDocumentStore`
- **Unit of Work:** `IUnitOfWork` for transactional consistency

### API

- **Style:** Minimal APIs (ASP.NET Core)
- **Endpoints:** versioned Minimal APIs listed in the
  [generated endpoint route map](../architecture/generated-endpoint-route-map.md)
- **Contracts:** split across `ViajantesTurismo.Admin.Contracts.Application`,
  `ViajantesTurismo.Admin.Contracts.Http`, and `ViajantesTurismo.Admin.Contracts.IntegrationEvents`

The Management booking overview reads at most ten summaries per request from
`GET /api/v1/bookings/page`. This route requires Booking Read and Payment Read. The API calculates
the status badges across all visible bookings and sorts before fetching the page. The default
order lists cancelled bookings first and uses booking date descending within each group. Booking
ID breaks ties for every sort.

The Management customer overview requests up to ten rows per page through `GET /api/v1/customers/page`.
It uses Customer Read and Customer Sensitive Read. The server sorts by name, email, or nationality
in either direction and uses customer ID to break ties. The response carries the total independently
of the displayed page.

Booking creation searches up to 20 options at a time after the form opens. Customer choices use
`POST /api/v1/customers/options/search` with Customer Read and Customer Sensitive Read. The companion
search excludes the principal before counting and selecting matches. Tour choices use
`POST /api/v1/tours/options/search` with Tour Read, match active tours by name or identifier, and
order by descending tour ID. Both searches match names without regard to case or accents.

Customer Edit uses the same bounded companion choices after the form becomes interactive. It keeps the
stored companion selection available while search is unavailable.

The Tour Details form uses its route tour. The Customer Details form reads the selected tour by ID
to show its current availability and price. The booking command still enforces booking eligibility
and capacity.

## Edits of tours and customers

`GET /api/v1/tours/{id:guid}` and `GET /api/v1/customers/{id:guid}` return the [version](../CODING_GUIDELINES.md#record-versions)
of the record as a strong `ETag`. The `PUT` of the same address replaces all details, so it requires `If-Match` with that
entity tag.

| Status | Problem code | Meaning |
| --- | --- | --- |
| `428 Precondition Required` | `precondition_required` | `If-Match` is missing. |
| `400 Bad Request` | `invalid_if_match` | `If-Match` is not `*` or a list of entity tags. |
| `412 Precondition Failed` | `precondition_failed` | The record changed after the read, or another command saved first. Nothing is stored. |

A new booking or payment also changes the entity tag of its tour. The commands on bookings, the retirement of a tour, the
customer import and the privacy erasure take no `If-Match`, because they do not replace details that the caller read
before. When one of them loses a race, it fails with `409 Conflict` and the problem code `concurrency_conflict`.

## Tour settings

The company chooses in one place which currency a new tour starts with: the Management Web page "Tour settings", or
`PUT /api/v1/tours/settings` with the `tour.settings.write` permission, which only the Admin role has. Until someone
chooses, it is EUR. `GET /api/v1/tours/settings` needs `tour.read`.

Staff can pick another currency for each tour. Changing the setting never changes a tour that already exists, and
`POST /api/v1/tours` always names the currency itself. The `PUT` takes no `If-Match`; when two changes race, the one that
saves last fails with `409 Conflict` and the problem code `concurrency_conflict`.

## Tour retirement

`DELETE /api/v1/tours/{id:guid}` retires a tour instead of removing its row, as
[ADR-047](../adr/20261119-retire-tours-with-booking-history.md) decides. It requires the `tour.delete` policy, which
defaults to the Admin role, and uses the mutation rate limit. The required query parameter `retirementId` is the
identifier that the caller chose for this retirement.

| Status | Meaning |
| --- | --- |
| `202 Accepted` | Admin committed the retirement and Catalog is still withdrawing the tour. `Location` points to `/api/v1/tours/{id:guid}/retirement`. |
| `204 No Content` | The retirement and the Catalog withdrawal are both complete. |
| `404 Not Found` | No tour matches the identifier. |
| `400 Bad Request` | `retirementId` is missing or empty. |
| `409 Conflict` | A pending or confirmed booking must be resolved first, another retirement already retired the tour, or `retirementId` belongs to another retirement. With the problem code `already_created`, this retirement is already committed; read its state from the status route. |
| `401`, `403`, `429` | The usual authentication, authorization and rate-limit outcomes. |

`GET /api/v1/tours/{id:guid}/retirement` uses the same policy, returns the pending or completed state with
`no-store`, and returns `404` when the tour has no retirement.

Admin rules:

- Retirement, new bookings, confirmation and tour edits all raise the version of the tour, so a booking cannot slip in
  while the tour retires. The command that saves last fails with `409 Conflict` and the problem code
  `concurrency_conflict`.
- Retirement commits the marker, its UTC time, the audit record with the opaque actor and the `admin.tour.retired`
  outbox entry in one transaction. A repeat after commit finds the marker and fails as already created, without a
  second audit or outbox record. A rollback leaves the tour active and emits nothing.
- Active tour reads exclude retired tours. Historical booking, payment and document reads, including the document
  source reader, still resolve them. A retired tour keeps its identifier; tour names may repeat.
- Bookings, payment history, document lineages, artifacts, audit rows and holds are kept, and refunds and hold actions
  stay available. Retirement is not a retention disposition; a physical purge needs its own approved policy.

Catalog completion:

- Catalog records a durable fence keyed by the source tour identifier. Creation, publication and retirement check it
  at their commit, so a delayed create or replay cannot make a retired tour public again.
- Catalog withdraws the public view, keeps the event history, and sends `catalog.tour.retirement-applied` in the same
  transaction as the fence. Admin then records completion. Failures leave the retirement pending, with observable
  retries and the existing worker recovery path.
- Catalog tour list and slug reads, and the Public Web pages that show tours, are served with `no-store`, so no cached
  response outlives the fence. Before granting the retirement permission on a deployment that served cacheable tour
  responses, drain the old replicas and purge those cached responses.
- Once a retirement has committed, roll forward only: keep the Catalog fence table and both event contracts, because
  dropping the fence could expose retained published rows again.

## Country and Currency Reference Data

Inventory of where country and currency data is used, and where each concern belongs.

### Country usages

| Project | Usage | Kind |
| --- | --- | --- |
| `Management.Web` `wwwroot/data/countries.json` | ISO 3166 alpha-2 code keyed list with names and metadata | Static data file |
| `Management.Web` `CountryService`, `ICountryService` | Loads the list once, falls back to ten common countries, maps demonyms to names | Lookup, singleton |
| `Management.Web` `CountrySelector` | Nationality and identification-country pickers on customer create and edit pages | UI |
| `Management.Web` customer import | Header matching for a `Country` column | Import mapping |
| `Admin.Domain` `AddressDefinition` | SharedKernel `CountryCode`, an officially assigned ISO 3166-1 alpha-2 code | Domain validation |
| `Admin.Domain` `PersonalInfo`, `IdentificationInfo` | Nationality: free text, required, sanitized, 128 characters at most | Domain validation |
| `Admin.Contracts.Application` `AddressDto`, customer DTOs | Plain string, no code list | Contract |

The domain accepts any non-empty nationality, so a stored nationality may be a name, a demonym, or a code.
Only the Management Web picker constrains input, and only for people using that form.

### Currency usages

| Project | Usage | Kind |
| --- | --- | --- |
| `SharedKernel.BuildingBlocks` `Currency` | ISO 4217 value object; tour pricing and payments carry one of BRL, EUR or USD | Domain value object |
| `Admin.Domain` payments | Obligations are kept in the tour's currency; settlement in another currency needs an approved FX quote into it; `AgreedFxQuote` rounds to cents | Business rules |
| HTTP contracts (`Admin.Contracts.Application`) | Every currency field is the ISO 4217 code string (`BRL`, `EUR`, `USD`); there is no currency enum | Contract |
| `Admin.Application` command handlers and `PaymentAccountMappings` | Parse request codes with `Currency.Create` and apply `FinancialCurrencies` (BRL, EUR or USD); an invalid code is a field validation error | Validation |
| `Admin.Infrastructure` tour and payment persistence | The tour `Currency` column (`varchar(3)`) and the currency inside protected payment state both store the ISO code | Persistence |
| `Management.Web` `CurrencyFormatter` | Symbol, display name, selectable code lists, symbol position, and two decimals in invariant culture, all keyed by code | Formatting |
| `Admin.Domain` `TourSettings` | The currency a new tour starts with (EUR until an Admin chooses another) | Business rules |
| `Management.Web` tour and payment pages | Currency pickers list codes from `CurrencyFormatter`; labels come from the display-name mapping | UI |

Catalog, Branding, and Public Web hold no country or currency data.

### Currency storage

Currencies are stored and exchanged only as ISO 4217 codes. The tour `Currency` column is `varchar(3)` and holds
`BRL`, `EUR` or `USD`; protected payment state uses the same codes.

### Ownership boundary

| Concern | Owner | Notes |
| --- | --- | --- |
| Which currencies exist and which settle payments | `Admin.Domain` | A business rule, not reference data; keep it in the enum and payment types |
| Rounding, FX conversion, per-currency validity | `Admin.Domain` | Already encapsulated in payment types |
| Currency symbol, symbol position, number format | `Management.Web` | Presentation only; depends on the viewer, not the data |
| ISO country list and display names | `Management.Web` | Static lookup for pickers; not a domain concept today |
| Whether a stored country must be a valid code | Undecided | Today a UI-only constraint; the domain would need a code type to enforce it |

### Lifetime and caching

- The country list is immutable per deployment, so a process-lifetime singleton loaded on first use is
  enough. No expiry or invalidation is needed. `CountryService` is registered that way.
- Currency symbols and positions are compile-time constants and need no cache.
- Neither list is served over HTTP, so the response caching rules in
  [Caching strategy](../caching-strategy.md) do not apply.

### Follow-up suggestions

These are suggestions, not committed work.

- Decide whether the domain should store a country as an ISO code value object. This changes persistence,
  import, and existing free-text rows, so it needs a migration plan and an owner decision first.
- Move the demonym table out of `CountryService` if the code decision above is taken, since codes make it
  unnecessary for new data.
- Keep the currency-to-symbol parity test over `CurrencyFormatter.TourCurrencies`, so a new currency cannot fall
  through to the generic symbol.
- Keep a shared library out of scope until a second application needs the same list.

## Testing

Admin behavior, unit, API, contract, infrastructure, integration, and system test projects validate
their matching runtime boundaries. See [test guidelines](../TEST_GUIDELINES.md) and the
[tests README](../../tests/README.md) instead of maintaining another project inventory here.

## Related Documentation

Use the [documentation source-of-truth map](../README.md#source-of-truth-map) for related repository guidance.
