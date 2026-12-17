# Multi-store consistency audit

Scope: source-controlled flows that touch more than one durable system, publish or consume
events, call external side effects, or run asynchronous processing.

## Summary

- Media upload and processing touch database rows and media object storage.
- Admin tour creation writes the Admin database and EF outbox rows in the same `SaveChanges` unit.
- Admin relays outbox envelopes into its PostgreSQL transport table. `Catalog.IntegrationEventWorker` claims
  transport batches and writes the Catalog event store behind Catalog's durable idempotency wrapper.
- Catalog projection processing reads the event store, writes read models, then writes a checkpoint.
- Public content, Branding settings, Catalog media metadata API, Admin
  booking/customer/tour mutations,
  and HTTP API clients are single-store or caller-side flows.

## Inventory

### Media original upload intake

- Trigger: `MediaImageUploadIntake.Accept`.
- Code: `src/ViajantesTurismo.Catalog.Application/Media/MediaImageUploadIntake.cs`.
- Systems touched: malware scanner, media object storage, Catalog database metadata.
- Failure window: object stored, then metadata persistence fails.
- Mitigation: deterministic object key. Compensation deletes the stored original object when metadata
  validation or persistence fails (`Accept_deletes_stored_object_when_metadata_persistence_fails`), and
  `MediaObjectReconciliationService` repairs an object whose delete fails.
- Recommendation: keep request-path compensation with reconciliation as the durable repair path.

### Media original processing

- Trigger: `MediaImageOriginalStoredIntegrationHandler.Handle`.
- Code: `src/ViajantesTurismo.Catalog.Application/Media/MediaImageOriginalStoredIntegrationHandler.cs`.
- Systems touched: media object storage and Catalog database metadata.
- Failure window: variants stored, then metadata update fails.
- Mitigation: deterministic variant keys. A failed delivery keeps its variants
  (`Handle_keeps_stored_variants_for_the_next_delivery_when_metadata_persistence_fails`), because a concurrent
  delivery can have published the same keys. The next delivery writes them again, and
  `MediaObjectReconciliationService` deletes variants that no image refers to.
- Recommendation: keep redelivery with reconciliation as the durable repair path.

### Admin tour creation to Catalog event stream

- Trigger: `CreateTourCommandHandler.Handle`.
- Code: `src/ViajantesTurismo.Admin.Application/Tours/CreateTour/CreateTourCommandHandler.cs`.
- Systems touched: Admin write database and `messaging.outbox_messages`.
- Failure window: the relay may stop after the Admin transaction commits or after a transport attempt.
- Existing mitigation: Admin aggregate rows and outbox rows are persisted in the same `SaveChanges`
  transaction through the shared EF Core outbox provider.
- Existing mitigation: the Admin relay uses leased claims and retry state, writes the Admin-owned
  PostgreSQL transport table, and leaves failed outbox rows retryable. `Catalog.IntegrationEventWorker` claims
  transport rows with `FOR UPDATE SKIP LOCKED` and lease/retry metadata.
- Recommendation: retain durable relay/worker monitoring; do not publish directly from `SavingChanges`.

#### SaveChanges failure semantics

EF Core applies all changes in one `SaveChanges` call in a transaction when the provider supports
transactions. If any change fails, the transaction rolls back and the database is left unmodified. If a
transaction is already active, EF Core creates a savepoint before saving and rolls back to it on failure.

The Admin write path therefore uses this rule:

- Dispatch domain events before the database write only to enqueue local outbox rows into the same
  `DbContext` transaction.
- Persist aggregate changes and outbox rows in the same `SaveChanges` call.
- Clear aggregate domain events only after `SavedChanges` confirms success.
- Do not clear domain events in `SaveChangesFailed`; discard the DbContext and rebuild state from the
  database in a new request. Saving the same tracked unit of work again can re-dispatch events while
  previously-added outbox entities are still tracked.
- A command runs once. The caller sends it again after a failure, with the same identifier.
- Do not publish integration events directly from `SavingChanges`; external publication happens later
  from durable outbox rows.

Sources: EF Core default transaction behavior, savepoints, `ISaveChangesInterceptor.SaveChangesFailed`,
and connection-resiliency guidance on transaction commit ambiguity:
<https://learn.microsoft.com/ef/core/saving/transactions>,
<https://learn.microsoft.com/dotnet/api/microsoft.entityframeworkcore.diagnostics.isavechangesinterceptor.savechangesfailed>,
<https://learn.microsoft.com/ef/core/miscellaneous/connection-resiliency#transaction-commit-failure-and-the-idempotency-issue>.

### Catalog Admin tour-created integration handler

- Trigger: `AdminTourCreatedIntegrationHandler.Handle`.
- Code: `src/ViajantesTurismo.Catalog.Application/Tours/AdminTourCreatedIntegrationHandler.cs`.
- Systems touched: inbound integration event and Catalog event store.
- Failure window: duplicate event delivery after a handler success or transient failure.
- Existing mitigation: `ExpectedStreamRevision.NoStream` prevents duplicate stream creation for the
  same Admin tour id.
- Existing mitigation: `Catalog.IntegrationEventWorker` resolves
  the SharedKernel `IdempotentIntegrationHandler<TIntegrationEvent>` through the generated typed envelope publisher.
  Catalog's idempotency entry guards the stable source and event id before the inner handler appends.
- Remaining risk: handler side effects still require replay-safe keys if completion fails after an
  externally visible side effect.

### Catalog integration idempotency wrapper

- Trigger: `IdempotentIntegrationHandler<TIntegrationEvent>.Handle`.
- Code: `src/ViajantesTurismo.Catalog.Infrastructure/CatalogIntegrationEventInbox.cs` registers the handlers with the SharedKernel decorator.
- Systems touched: idempotency store plus inner handler side effects.
- Failure window: inner handler succeeds, then `Complete` fails; the next delivery runs the handler again.
- Existing mitigation: handlers are safe to repeat. The stream revision, unique indexes and position checks
  turn a repeat into no change or into a conflict, and a completed entry stops later deliveries.
- Two deliveries that meet: both can run the handler. The database accepts one of them, the other fails, and the
  transport delivers it again (`CatalogRedeliveryPostgreSqlTests`).
- Runtime: `SharedKernel.Idempotency.EntityFrameworkCore` provides
  `EfIdempotencyStore<TContext>` and maps entries to Catalog's `messaging.idempotency_keys`.
  `Catalog.IntegrationEventWorker` consumes through this wrapper.
- Recommendation: keep handler side effects idempotent by stable keys plus safe conflict handling, and
  retain the durable Catalog idempotency row as the delivery guard for message ingress.

### Catalog event-store projection runner

- Trigger: the SharedKernel `ProjectionRunner`, configured by `CatalogProjectionRunnerOptions`.
- Code: `src/ViajantesTurismo.Catalog.Infrastructure/Tours/CatalogProjectionRunnerOptions.cs`.
- Systems touched: event store, projection read model store, projection checkpoint store.
- Failure window: read model write succeeds, then checkpoint write fails.
- Existing mitigation: checkpoint is written after applying events; retry replays the same events.
  The read-model upsert uses event position, so repeated projection is safe. Two projections that update one
  row at the same time do not merge: the concurrency tokens of the row let one through, and the next poll of
  `ProjectionHostedService` applies the event that failed.
- Recommendation: no change. If projections gain non-idempotent side effects, add a projection
  inbox/checkpoint transaction or make each projection idempotent per event position.

### Catalog media metadata management API

- Trigger: `CatalogMediaEndpoints.ReviewMediaImageAccessibility`.
- Code: `src/ViajantesTurismo.Catalog.Api/Media/CatalogMediaEndpoints.cs`.
- Systems touched: Catalog media metadata and public response cache.
- Concurrent reviewer boundary: the review and the draft require `If-Match` with the version of the image. A false condition
  returns 412 and stores nothing.
- Failure window: a metadata write can succeed while cache eviction fails.
- Existing mitigation: cache invalidation is attempted after the write. The cache has a finite freshness interval.
- Recommendation: no change.

### Public content management

- Trigger: `CatalogPublicContentEndpoints.UpsertPublicContent`.
- Code: `src/ViajantesTurismo.Catalog.Api/PublicContent/CatalogPublicContentEndpoints.cs`.
- Systems touched: Catalog database only.
- Failure window: single durable store. The unique key index decides between two first saves of one key, and the
  other save answers `409 Conflict`. The version of a stored entry decides between two changes of it, and the other
  change answers `412 Precondition Failed`.
- Recommendation: no multi-store pattern.

### Branding settings management

- Trigger: `BrandingEndpoints.SaveSettings` in the Branding module hosted by Catalog.Api.
- Code: `src/ViajantesTurismo.Branding.AspNetCore/BrandingEndpoints.cs`.
- Concurrent editor boundary: Management `GET` returns source epoch/revision and a strong opaque ETag; full-state
  `PUT` requires `If-Match`. A syntactically valid false condition returns 412 without
  current/history/outbox changes or automatic retry; RFC 9110 list and existing-singleton `*` semantics
  remain valid.
- Systems touched by the write: Branding current state, append-only full-state revision, and
  context-qualified `branding.outbox_messages` in one local transaction. The relay later inserts a
  `ConsumerName = 'admin'` row into the Catalog database's default
  `messaging.transport_messages` mapping and marks the Branding outbox row published in one
  `BrandingDbContext` transaction.
- Consumer transactions: `Admin.IntegrationEventWorker` claims and updates retry/poison/`ProcessedAt` in
  Catalog-database `messaging.transport_messages`; a separate Admin transaction commits Branding
  inbox, projection, source epoch/revision watermark, and audit state.
- Failure windows: a relay crash before its commit leaves neither transport enqueue nor outbox ack. A
  worker crash after the Admin commit but before transport ack causes lease-expiry redelivery; Admin
  inbox identity and epoch/revision comparison make it a no-op. Source-to-Admin lag remains visible in
  producer/consumer watermarks and poison health.
- Recommendation: use the Branding transactional outbox and Admin inbox/idempotency boundary from
  [ADR-040](../adr/20260724-branding-module-co-hosting-and-state-distribution.md). Do not use a dual
  write, Admin-to-Catalog HTTP, or a cross-database transaction. Gate document generation during an
  audited atomic reseed or source-epoch rewind.

### Tour retirement across Admin and Catalog

- Trigger: `DeleteTourCommandHandler.Handle`, answered by `CatalogTourRetirementAppliedIntegrationHandler` in the
  Admin worker.
- Code: `src/ViajantesTurismo.Admin.Application/Tours/DeleteTour/DeleteTourCommandHandler.cs`,
  `src/ViajantesTurismo.Catalog.Application/Tours/AdminTourRetiredIntegrationHandler.cs`, and
  `src/ViajantesTurismo.Admin.IntegrationEventWorker/CatalogTourRetirementAppliedIntegrationHandler.cs`.
- Systems touched: the Admin write database and its outbox, the Catalog event store with its retirement fence and
  outbox, and the Admin database again when completion is recorded.
- Failure window: the retirement commits in Admin while Catalog has not yet withdrawn the tour, or Catalog commits
  the withdrawal while the answer has not reached Admin.
- Existing mitigation: each side commits its state and its outbox row in one transaction, and the consumers are
  idempotent. The retirement stays pending and retryable until Admin records completion, and
  `GET /api/v1/tours/{id}/retirement` shows the state. See
  [Tour retirement](../bounded-contexts/Admin.md#tour-retirement).
- Recommendation: keep the two-way outbox exchange; do not call Catalog over HTTP from the Admin command.

### Admin customer, booking, and import mutations

- Trigger: Admin application command handlers except tour-create and tour-retirement integration dispatch.
- Code: `src/ViajantesTurismo.Admin.Application/**`.
- Systems touched: Admin write database only.
- Failure window: single durable store.
- Recommendation: no change for multi-store consistency.

### Database initialization

- Trigger: `DatabaseInitializationWorker.Run`.
- Code: `src/ViajantesTurismo.DatabaseInitializer/DatabaseInitializationWorker.cs` and
  `src/ViajantesTurismo.Admin.Infrastructure/DevelopmentDataInitializer.cs`.
- Systems touched: the Branding settings revision and outbox row in the Catalog database, and Development-only Admin
  data initialization. The initializer changes no schema: the EF migrations of Admin, Catalog, Branding, and
  Management Security, including the Catalog event-store schema, run before it as separate AppHost resources.
- Failure window: the migrations span independent stores and can complete before a later store fails.
  Development data initialization is atomic within the Admin database.
- Existing mitigation: EF migrations are rerunnable.
  `DevelopmentDataInitializer.Initialize` inserts the complete synthetic data set in one transaction,
  tolerates one concurrent initializer, and runs only in Development.
- Recommendation: no production outbox/inbox. Keep migrations rerunnable and preserve the atomic,
  Development-only data initialization boundary.

### Frontend and contract HTTP API clients

- Trigger: web frontend calls through contract-owned typed clients.
- Code: `src/ViajantesTurismo.Management.Web/Program.cs`, `src/*Contracts/*ApiClient.cs`.
- Systems touched: caller process and remote HTTP API; no local durable write in the same flow.
- Failure window: caller-visible HTTP failure only.
- Recommendation: no multi-store pattern. Keep timeout/retry policy in shared HTTP client defaults.

## SharedKernel building blocks

- Reusable compensation helper: `SharedKernel.BuildingBlocks.Compensation`, because request-path
  compensation is a common host-agnostic workflow primitive with the media cleanup callers.
- Outbox/inbox primitives: small EF Core provider code in
  `SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore` and
  `SharedKernel.Idempotency.EntityFrameworkCore`; storage-neutral contracts live in
  `SharedKernel.Messaging.IntegrationEvents` and `SharedKernel.Idempotency`.
- The SharedKernel EF provider defaults used by the Admin and Catalog mappings place messaging
  tables in the `messaging` schema. ADR-040's context-qualified Branding outbox is the explicit
  `branding.outbox_messages` exception; Branding-to-Admin transport still uses the Catalog database's
  default `messaging.transport_messages` mapping.

## Follow-up implementation candidates

1. Add operational alerting for exhausted relay/consumer retries and expired claims.
