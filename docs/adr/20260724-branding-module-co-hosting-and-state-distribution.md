# ADR-040: Branding Module Co-hosting and State Distribution

**Status**: Accepted - 2026-07-24

**Amended**: 2026-10-24 - worker hosts follow bounded-context ownership; the Branding-to-Admin consumer runs in
the Admin-owned `Admin.IntegrationEventWorker`.

**Amended**: 2026-10-25 - contraction complete. With no production deployment, the standalone
`ViajantesTurismo.Branding.ApiService` host and Admin's Branding HTTP edge were removed directly.

**Amended**: logo bytes travel in the settings-changed event so Admin documents embed them without a live fetch.

**Amended**: 2026-12-12 - the deviation that let the Admin Branding consumer retry without limit is resolved. A fenced
event is deferred without using an attempt, and other failures are poisoned at the attempt limit the Catalog
consumers use.

## Context

Branding is a small business capability with its own settings, permissions, persistence, public reads,
and management writes. Before this decision it ran in a separate `Branding.ApiService` process, some
ViajantesTurismo HTTP contracts and route segments were in `SharedKernel.Branding`, and Admin document
generation read Branding through API-to-API HTTP.

The process boundary is more expensive than the capability requires, but moving Branding into Catalog's
domain or tables would erase useful ownership. Admin also needs a durable local view without receiving a
Catalog database credential or adding an ordinary synchronous dependency on Catalog availability.

The production hosting platform, concrete runtime identities, database role names, and identity provider
are not selected. This decision therefore defines required boundaries; it does not claim that the topology
is deployed or production-ready.

## Decision

### Module and host boundaries

- Branding stays an independent logical module that owns the `branding` schema, its contracts, permissions and
  migrations, and is co-hosted in `ViajantesTurismo.Catalog.Api`. Co-hosting transfers none of that to Catalog.
  There is no standalone Branding executable.
- Catalog and Branding deliberately share one process, failure domain, memory space and credential blast radius.
  Separate DbContexts, schemas, roles, transactions and route policies reduce accidental coupling; they are not a
  security sandbox.
- `SharedKernel.Branding` keeps only host-agnostic validation and normalization. HTTP and integration-event
  contracts, behavior, infrastructure and route segments are ViajantesTurismo-owned.

### State distribution to Admin

- Branding keeps one authoritative current-state record with a source epoch and a monotonic positive revision.
  Each write appends an immutable full-state revision and enqueues the full snapshot in its own Branding outbox,
  in one transaction. This is event-carried state transfer, not event sourcing.
- The Branding relay hands envelopes for consumer `admin` to the Catalog database's existing transport table.
  The Admin-owned `Admin.IntegrationEventWorker` claims them with a transport-only Catalog credential and applies
  them to an Admin-owned projection through an Admin inbox and an epoch and revision watermark.
- Admin reads Branding only from that local projection. It has no Catalog or Branding database or HTTP
  credential, and document generation fails closed while the projection is missing or recovering.
- A source restore that rewinds the revision rotates the epoch through an audited recovery; ordinary delivery
  never switches epochs.
- Ordinary production API-to-API HTTP is not used for Branding state. gRPC is reserved for a future, demonstrated
  synchronous seam.

### HTTP seams

- Management writes use optimistic concurrency: `GET` returns a strong epoch and revision `ETag`, and `PUT`
  requires `If-Match`, so a concurrent edit is refused instead of overwritten.
- Public Branding reads use the host-local output cache with a short fresh and stale window; no distributed cache
  is added without a freshness, scale or invalidation requirement.
- Catalog.Api authenticates Catalog and Branding routes with separate exact-audience bearer schemes
  (`CatalogBearer`, `BrandingBearer`); no route accepts both audiences.

### Extraction criteria and non-decisions

Reconsider a standalone Branding process or database only for a demonstrated need: credentials that must not
share one process, independent availability, scaling or deployment, tenant or regulatory isolation, a different
backup or retention policy, or measured resource contention. Extraction keeps the same contracts and state
transfer semantics. This decision adds no SignalR, SSE, WebSockets, distributed cache, event-sourcing model or
projection framework.

The transport, recovery, concurrency, cache and authorization mechanics, and the one deviation from this decision
that remains open (old-epoch outbox rows are not superseded at the source), are maintained in
[Branding](../branding.md#state-and-delivery). Production roles are listed in
[Branding co-hosting readiness](../operations/production-readiness.md#branding-co-hosting-readiness), and cache
lifetimes in the [caching strategy](../caching-strategy.md).

## Consequences

### Positive

- Branding keeps clear data, contract, permission, and migration ownership without its own executable.
- Admin document generation becomes independent of Catalog HTTP and database availability after its local
  projection is seeded.
- Full-state events, monotonic revisions, transactional outbox delivery, inbox idempotency, and watermarks make
  out-of-order delivery and replay explicit without an event-sourcing framework.
- Co-hosting reuses the existing Catalog process and host-local output cache without adding Redis or another
  protocol.

### Negative

- Full-state revision and event records duplicate a small document by design and require retention sizing.
- Admin may serve its last applied Branding projection while delivery is delayed; watermark and poison health
  must make that staleness visible.
- SharedKernel EF messaging needs context-qualified composition before Branding and Catalog outboxes can safely
  coexist in one host.
- Catalog and Branding share one process and all credentials available to it; logical module boundaries cannot
  contain a full process compromise or process-wide availability failure.

## Alternatives Considered

1. **Keep a permanent standalone Branding service** - rejected because current scale does not justify the
   process, deployment, credential, and synchronous-call overhead.
2. **Fold Branding into the Catalog domain and tables** - rejected because process co-location does not justify
   losing Branding's logical, schema, permission, and migration ownership.
3. **Let Admin call Catalog HTTP or read the Catalog database** - rejected because it adds availability coupling
   or cross-context credentials and weakens least privilege.
4. **Event-source Branding or adopt a projection framework** - rejected because one current document plus
   immutable full-state revisions and a small consumer are sufficient.
5. **Add distributed cache, gRPC, or real-time push** - rejected because the accepted freshness window and
   asynchronous state transfer meet current requirements.

## Links

- [Back to ADR Index](../ARCHITECTURE_DECISIONS.md)
- [Branding](../branding.md)
- [Catalog bounded context](../bounded-contexts/Catalog.md)
- [Events and Messaging](../domain/EVENTS_AND_MESSAGING.md)
- [Caching strategy](../caching-strategy.md)
- [Runtime wiring and deployment mapping](../architecture/runtime-wiring-and-deployment.md)
- [Production readiness and operations](../operations/production-readiness.md)
- Related: [ADR-034: Bounded Context Databases and Outbox Ownership](20260705-bounded-context-databases-and-outbox-ownership.md)
- Related: [ADR-037: Deterministic, No-Network Build-Time OpenAPI Generation](20260715-deterministic-no-network-build-time-openapi-generation.md)
- Related: [ADR-049: Provider-Neutral OIDC BFF Authorization](20260711-provider-neutral-oidc-bff-authorization.md)
