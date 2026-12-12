# Architecture Decisions (ADR Index)

This is the index of architecture decisions for **ViajantesTurismo**. We use short, linkable, versioned ADRs in
`docs/adr/`.

For the current implementation map and runtime diagrams, see
[Architecture overview](architecture/README.md).

## Conventions

- One decision per file
- File name: `YYYYMMDD-title.md` (e.g., `20260705-bounded-context-databases-and-outbox-ownership.md`)
- File title must include the ADR identifier (e.g., `# ADR-034: Bounded Context Databases and Outbox Ownership`)
- Sections: Context · Decision · Consequences · Alternatives (if applicable) · Status · Links
- Each file must include a link back to this index in the **Links** section
- When a decision is replaced, add a **Superseded by** link in the older ADR and a **Supersedes** link in the new one
- Numbers are never reused, so the index is not contiguous.

## What needs an ADR

Write an ADR only for a choice this repository made between viable alternatives, where the rejected option was
reasonable and the choice has a lasting cost. State the decision, the alternatives and the consequences, and link
to the guide or feature page that holds the detailed rules.

Do not write an ADR for standard practice, a style rule, or a feature specification. Put standard practice in the
owning guideline, such as the [coding guidelines](CODING_GUIDELINES.md), [test guidelines](TEST_GUIDELINES.md) or
[domain validation](DOMAIN_VALIDATION.md); business rules in [domain documentation](domain/AGGREGATES.md); and
feature mechanics in the page for that feature.

## Index

### Testing

- **[ADR-018](adr/20260228-test-parallelization-with-assembly-fixtures.md)** — Test Parallelization with xUnit v3
  Assembly Fixtures

### Architecture & Boundaries

- **[ADR-020](adr/20260523-web-frontends-by-audience-not-by-bounded-context.md)** — Web Frontends by Audience, Not by
  Bounded Context
    - Guidance: [`Management.Web` module boundary governance](../src/ViajantesTurismo.Management.Web/README.md#module-boundary-governance)
- **[ADR-021](adr/20260621-catalog-bounded-context-for-public-tour-presentation.md)** — Catalog Bounded Context for
  Public Tour Presentation
- **[ADR-025](adr/20260621-event-source-catalog-tour-presentation.md)** — Event Source Catalog Tour Presentation
- **[ADR-031](adr/20260702-contract-owned-api-clients.md)** — Contract-Owned API Clients
- **[ADR-034](adr/20260705-bounded-context-databases-and-outbox-ownership.md)** — Bounded Context Databases and Outbox
  Ownership
- **[ADR-037](adr/20260715-deterministic-no-network-build-time-openapi-generation.md)** — Deterministic, No-Network
  Build-Time OpenAPI Generation
- **[ADR-039](adr/20260719-generated-messaging-dispatch-ownership.md)** — Generated Messaging Dispatch Ownership
- **[ADR-040](adr/20260724-branding-module-co-hosting-and-state-distribution.md)** — Branding Module Co-hosting and
  State Distribution
- **[ADR-042](adr/20261024-ddd-standards-enforcement.md)** — Enforce DDD Domain Standards with SharedKernel Analyzers
  and Architecture Tests

### Data & Persistence

- **[ADR-035](adr/20260707-postgresql-access-policy.md)** — PostgreSQL Access Policy
- **[ADR-041](adr/20261020-catalog-media-metadata-and-object-ownership.md)** — Catalog Media Metadata and Object
  Ownership
- **[ADR-046](adr/20261118-governed-postgresql-migrations.md)** — Governed PostgreSQL Migrations (Superseded by
  ADR-050)
- **[ADR-050](adr/20261212-schema-changes-ship-as-ef-core-migrations.md)** — Schema Changes Ship as EF Core
  Migrations

### Security

- **[ADR-049](adr/20260711-provider-neutral-oidc-bff-authorization.md)** — Provider-Neutral OIDC BFF Authorization

### Features

- **[ADR-036](adr/20260710-generated-travel-document-format-and-workflow.md)** — Generated Travel Document Format and
  Workflow
- **[ADR-047](adr/20261119-retire-tours-with-booking-history.md)** — Tour Retirement with Retained Booking History

### Versioning & Release

- **[ADR-032](adr/20260704-versioning-and-release-governance.md)** — Versioning and Release Governance
