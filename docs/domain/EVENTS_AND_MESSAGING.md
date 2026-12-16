# Events and Messaging

This document defines the durable event and messaging direction for ViajantesTurismo.

## Principles

- Domain events and integration events are separate concepts.
- Domain events belong to DDD aggregate logic and stay inside one bounded context.
- Integration events are explicit cross-boundary contracts.
- Event dispatch stays in its owning module and uses generated typed dispatch instead of mediator composition.
- Event dispatch APIs must remain typed and compiler-safe.
- CloudEvents are transport envelopes for integration events, not domain model primitives.
- Inbox, outbox, idempotency, and projections are infrastructure/runtime concerns, not aggregate
  responsibilities.

## Ubiquitous Language

Use event language for facts and contracts. Use messaging language for delivery, runtime state, and
transport boundaries.

| Term | Meaning |
| --- | --- |
| `DomainEvent` | Business fact raised by an aggregate inside one bounded context. |
| `IntegrationEvent` | Explicit, versioned, cross-boundary event contract. |
| `EventEnvelope` | Serialized event identity, type, time, source, content type, payload, and metadata. |
| `Message` | Delivery or processing unit carrying an envelope through a runtime boundary. |
| `OutboxMessage` | Durable outbound message with an envelope and publish state. |
| `InboxMessage` | Durable inbound message with an envelope and processing or de-duplication state. |
| `IdempotencyEntry` | Generic operation ledger keyed by scope and key. |
| `CloudEvent` | Standards-based event envelope used at interoperability boundaries. |

An integration event is the typed contract. A CloudEvent is an envelope. An outbox row is a durable
message record. These concepts should not be represented by one catch-all type.

## SharedKernel Modules

### `SharedKernel.Domain`

Owns DDD primitives:

- `IIdentified<TId>`.
- `IEntity<TId>`.
- `IAggregateRoot`.
- `IAggregateRoot<TId>`.
- `IDomainEvent`.
- `ValueObject`.
- Domain event recording and dequeueing.
- `IDomainEventDispatcher`, `IDomainEventDispatchHandler`, and `CompositeDomainEventDispatcher`.
- Generated typed outbox and audit dispatch composition.

### `SharedKernel.BuildingBlocks`

Owns reusable value objects and small cross-context primitives:

- `DateRange`.
- Future source-generated value-object conventions.

`SharedKernel.Domain.EntityFrameworkCore` owns the SaveChanges interceptor used before the owning
transaction commits. The integration-event source generator owns exhaustive domain-event-to-outbox
mapping calls. The mediator generator does not discover domain event handlers or register a competing
dispatcher.

### `SharedKernel.Messaging.IntegrationEvents`

Owns typed integration-event abstractions, conventions, and transport boundaries. Concrete event
payload contracts remain in their application/bounded-context contract modules:

- `IIntegrationEvent`.
- `IIntegrationEventHandler<TIntegrationEvent>`.
- `IIntegrationEventSerializer` and `IEventEnvelopePublisher` boundaries.
- Event type and version conventions.

The integration-event generator emits closed, typed serialization, deserialization, envelope delivery,
and domain-event mapping cases for each host compilation. It does not emit runtime registries,
reflection, or ordinary-flow service-provider lookup.

### `SharedKernel.Messaging.IntegrationEvents.CloudEvents`

Owns the current CloudEvents mapping adapter:

- Typed integration event to CloudEvents mapping.
- CloudEvents to typed integration event mapping.
- CloudEvents source, subject, type, and content-type conventions.

Bounded-context domain and application projects should not depend directly on this adapter.

Use `SharedKernel.Messaging.CloudEvents` only if a future storage-neutral `EventEnvelope` adapter is
needed. Keep `SharedKernel.Messaging.IntegrationEvents` focused on typed integration-event contracts and
dispatch.

### `SharedKernel.Messaging`

Storage-neutral messaging abstractions that are not specific to domain events,
integration events, or event sourcing:

- `EventEnvelope` concepts.
- Message identity and metadata conventions.
- Shared envelope validation.
- Runtime-neutral outbox and inbox contracts, if needed.

Provider-specific persistence remains outside this module. EF Core messaging providers live in
`SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore`,
`SharedKernel.Idempotency.EntityFrameworkCore`, and `SharedKernel.Domain.EntityFrameworkCore`.

### `SharedKernel.Idempotency`

Owns idempotency abstractions:

- `IdempotencyKey`.
- `IdempotencyScope`.
- `IIdempotencyStore`.
- Processed operation or message identity.

Idempotency applies to integration inbox processing, command/request handling, projection
checkpointing, and future endpoint runtime flows. Persistence belongs in infrastructure or adapter
projects.

### `SharedKernel.EventSourcing`

Owns event-sourcing abstractions:

- `EventSourcedAggregateRoot<TId>`.
- `IEventStore`.
- `IEventSerializer`.
- `StreamId`.
- `StreamVersion`.
- `EventSequence`.
- `IProjection`.
- `IProjectionCheckpointStore`.

Event-sourcing infrastructure may use PostgreSQL first, but the SharedKernel abstractions should
remain storage-neutral.

### Provider Modules

Provider-specific reusable infrastructure belongs in `SharedKernel.<Capability>.<Provider>` modules.
For example, `SharedKernel.EventSourcing.Npgsql` contains PostgreSQL event-store and projection
checkpoint persistence, while `SharedKernel.EventSourcing` remains storage-neutral.

Bounded-context infrastructure owns composition, schema naming, migrations, read models, and
context-specific operational policy. Generated and runtime ownership is explicit:

| Capability | Owner | Registration and lifetime |
| --- | --- | --- |
| Request, stream, and notification dispatch | `SharedKernel.Mediator.SourceGenerator` | `AppMediator` is scoped; closed `Func<T>` dependencies resolve scoped handlers lazily, preserve pipeline order, and avoid a general runtime registry. |
| Domain event handling and transactional outbox mapping | Domain-event provider generators | A scoped `CompositeDomainEventDispatcher` invokes generated typed handlers for outbox and audit mappings. |
| Integration-event serialization | `SharedKernel.Messaging.IntegrationEvents.SourceGenerator` | `IIntegrationEventSerializer` is singleton and receives closed `JsonTypeInfo<T>` dependencies. |
| Background envelope delivery | `SharedKernel.Messaging.IntegrationEvents.SourceGenerator` | One consumer scope owns each claimed batch and generated publisher. Each envelope gets an asynchronously disposed child scope that resolves its closed typed handler; messages remain sequential. |
| Outbox persistence and relay | `SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore` | Co-hosting requires context-qualified mapping and registration; each module chooses its schema/table and relay/retry policy. |
| Inbox idempotency | `SharedKernel.Idempotency.EntityFrameworkCore` | Owns `EfIdempotencyStore<TContext>` and its model configuration. In `SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore`, `AddIntegrationEvents<TContext>().WithInbox()` is the integration-event composition call; `WithOutbox()` does not register an inbox. |

ADR-040 requires context qualification before one process composes multiple module DbContexts. The
SharedKernel default outbox mapping is `messaging.outbox_messages`; current Admin and Catalog contexts
use that default in their separate databases. Generic EF messaging code must also permit a qualified
exception without changing the default: target Branding owns `branding.outbox_messages` in the Catalog
database. Co-hosting does not merge the Catalog and Branding outbox transactions.

Branding state distribution follows ADR-040: a Branding write atomically saves current state, appends
an immutable full-state revision, and enqueues `BrandingSettingsChangedIntegrationEvent` with a non-empty source
epoch, positive source revision, and immutable full snapshot. The Branding relay atomically inserts the
`ConsumerName = 'admin'` envelope into the Catalog database's default
`messaging.transport_messages` table and marks the Branding outbox row published. The worker commits
Admin inbox/projection/watermark before transport acknowledgement; lease-expiry redelivery is safe when
a crash occurs between those commits. This is event-carried state transfer, not event sourcing; Admin
receives no source database or HTTP credential.

See the
[SharedKernel module rules](../architecture/boundaries-and-dependencies.md#current-sharedkernel-module-map) for naming
and boundary rules.

Generated code owns closed mechanical dispatch only; business behavior, persistence transactions,
leases, retries, idempotency, and authorization remain in their runtime owners. Dynamic registries are
not part of the generated path.

| Boundary | Runtime entry | Generated responsibility | Runtime/business responsibility |
| --- | --- | --- | --- |
| Admin commands that return results | Endpoint to scoped `ISender` | Closed request and pipeline calls | Handler orchestration and `SaveEntities(ct)`. The shared transaction behavior owns commit and rollback, and runs each command once. |
| Regular mediator use case | Caller to scoped `AppMediator` | Closed request/stream/notification and pipeline calls | Handler business behavior and configured pipeline semantics. |
| Admin persistence | `SaveChanges` interceptor to composite domain-event dispatcher | Exhaustive typed outbox and audit mappings plus typed serialization | EF transaction, aggregate state, outbox/audit atomicity, and post-save domain-event clearing. |
| Durable delivery | Admin relay to PostgreSQL transport to worker batch to generated publisher | Closed envelope deserialization and typed handler selection | `FOR UPDATE SKIP LOCKED`, batch claim/publisher scope, per-envelope handler scope, sequential processing, lease/retry, Catalog idempotency, and handler side effects. |
| Branding-to-Admin delivery | Branding relay to Catalog-database PostgreSQL transport to worker to Admin projection | Closed `BrandingSettingsChangedIntegrationEvent` serialization and handler selection | Atomic outbox/transport handoff, separate Admin commit and transport ack, epoch/revision watermark, finite retry/poison/replay, and reseed audit. |

## Domain Events

Domain events describe business facts inside one bounded context. Aggregates raise them as part of
state transitions.

Domain events should:

- Be raised by aggregate behavior.
- Be meaningful within one bounded context.
- Avoid transport, serialization, and CloudEvents concerns.
- Be dispatched after successful domain work according to the owning application policy.
- Not automatically publish integration events.

Example shape:

```csharp
public interface IDomainEvent;

public interface IDomainEventDispatcher
{
    ValueTask Dispatch<TDomainEvent>(TDomainEvent domainEvent, CancellationToken ct)
        where TDomainEvent : IDomainEvent;
}

```

## Integration Events

Integration events are explicit contracts between bounded contexts or external systems.

Integration events should:

- Be saved intentionally from domain event dispatch when a domain event needs cross-boundary
  notification.
- Be versioned and named with stable event type identifiers.
- Avoid referencing domain entity types.
- Be persisted through outbox when they must be reliably published with local state changes.
- Be processed through inbox when consumed from another boundary.

Not every domain event produces an integration event. Domain event handlers can perform in-process work,
call local application dependencies, update local read models, or do nothing externally. When an
integration event is required, the domain event dispatch path is the only place that should create and
save that integration event. Controllers, API endpoints, command handlers, and background jobs should not
publish or persist integration events directly.

This keeps outbound contracts tied to committed domain facts while avoiding accidental external messages
for domain events that are purely local.

When integration events are persisted through an EF Core outbox, aggregate rows and outbox rows must be
saved in the same `SaveChanges` transaction. Domain events should be cleared only after save success;
after a failed save, discard the DbContext and retry with a fresh unit of work rather than retrying the
same tracked entities and already-added outbox rows.

```mermaid
flowchart LR
    aggregate[Aggregate records domain event]
    handler[Application handler saves domain state]
    dispatcher[Domain event dispatcher]
    outbox[(Integration outbox)]
    publisher[Outbox publisher]
    transport[Transport adapter]

    aggregate --> handler
    handler --> dispatcher
    dispatcher -->|only for generated external mappings| outbox
    outbox --> publisher
    publisher --> transport
```

Example shape:

```csharp
public interface IIntegrationEvent;

public interface IIntegrationEventHandler<in TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    ValueTask Handle(TIntegrationEvent integrationEvent, CancellationToken ct);
}
```

## CloudEvents

CloudEvents are used at integration boundaries.

Recommended fields:

- `id`: integration event id, preferably Guid v7.
- `source`: bounded context or service, such as `ViajantesTurismo.Admin`.
- `type`: stable event type, such as `viajantesturismo.admin.tour.created.v1`.
- `subject`: aggregate or resource id.
- `time`: occurrence timestamp.
- `datacontenttype`: `application/json`.
- `dataschema`: optional schema URI when schema publication exists.

The typed event remains the code contract. CloudEvents is an adapter/envelope standard for
transport and interoperability.

## Inbox and Outbox

Inbox and outbox tables are part of the architecture.

### Outbox

Use an outbox when a bounded context publishes integration events as part of a state change.

Purpose:

- Persist integration events in the same transaction as local state changes.
- Dispatch later through a background dispatcher.
- Avoid event loss after database commit and before transport publish.

Runtime shape:

- Core contracts live in SharedKernel abstractions.
- Storage-neutral integration-event abstractions and envelope contracts live in
  `SharedKernel.Messaging.IntegrationEvents`; concrete application event payloads stay with their owner.
- EF Core outbox provider code lives in `SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore`.
- EF Core idempotency provider code lives in `SharedKernel.Idempotency.EntityFrameworkCore`.
- EF outbox messages default to `messaging.outbox_messages`.
- `AddIntegrationEvents<TContext>()` registers nothing by itself; each chained `With*` call adds one part.
  `WithOutbox()` registers only the EF outbox and its default model configuration. `WithStorage(...)`
  configures `IntegrationEventStorageOptions` for a context-owned schema, outbox table, and transport table.
- Branding owns `branding.outbox_messages`; Admin and Catalog keep the default in their respective databases.
- `WithInbox()` delegates to the `SharedKernel.Idempotency.EntityFrameworkCore` provider and registers only
  the shared idempotency store and inbox table model configuration. It accepts an optional
  `IdempotencyStorageOptions` callback.
- `WithPostgreSqlOutboxRelay()` registers the relay, its `FOR UPDATE SKIP LOCKED` claims and the hosted
  service that runs it. A failed publication stores only the exception type in `LastPublishError`, never the
  exception message, because a message can contain payload or personal data.
- Admin supplies AOT-safe `JsonTypeInfo<T>` metadata; generated composition registers the closed
  `IIntegrationEventSerializer` before the EF outbox resolves it.
- Provider models and EF migrations are authoritative for envelope, payload, publication, retry/error,
  and claim fields; do not duplicate their volatile column inventory here.
- Admin runtime registers the PostgreSQL transport producer and outbox relay. Relayed Admin events enter
  Admin-database `messaging.transport_messages` with `ConsumerName = 'catalog'`, claimed by
  `Catalog.IntegrationEventWorker`.
- Catalog API runs its own outbox relay for Catalog-originated media processing events and dispatches
  them to registered in-process handlers.
- Target Branding uses Catalog-database `messaging.transport_messages` with
  `ConsumerName = 'admin'`; the default transport table name is not changed by Branding's qualified
  outbox mapping.
- The [generated event/message flow map](../architecture/generated-event-message-flow-map.md) is the
  source-derived contract, mapping, registration, and handler inventory.

### Context-qualified EF composition

Without `WithStorage(...)`, the registrations retain `messaging.outbox_messages`,
`messaging.transport_messages`, and `messaging.idempotency_keys`, so an existing single-context
application has no model or migration drift. Co-hosted contexts must give each migration-owned table
a distinct schema/table pair:

```csharp
services.AddIntegrationEvents<ModuleDbContext>()
    .WithStorage(storage =>
    {
        storage.Schema = "messaging";
        storage.OutboxSchema = "branding";
        storage.OutboxTableName = "outbox_messages";
        storage.TransportTableName = "transport_messages";
        storage.ExcludeTransportFromMigrations = true;
    })
    .WithOutbox()
    .WithInbox(storage =>
    {
        storage.Schema = "module_messaging";
        storage.TableName = "idempotency_keys";
    })
    .WithPostgreSqlTransportProducer("downstream")
    .WithPostgreSqlOutboxRelay();
```

`Schema` remains the default for both integration-event tables. A non-null `OutboxSchema` or
`TransportSchema` overrides that default only for its table; leaving either override null preserves
the `Schema` mapping. In the example, the context owns `branding.outbox_messages` while publishing to
`messaging.transport_messages`.

A transport-consumer-only context chains `WithStorage(...)`, when it needs other tables, and
`WithPostgreSqlTransportConsumer(...)`. Only `WithHostedConsumer()` starts the consumer in the process. The
hosted relay and the hosted consumer stay idle while a process generates OpenAPI documents.

`IIntegrationEventOutbox`, `IIdempotencyStore`, and transport producers are keyed by
`typeof(TContext)`. Resolve outbox/idempotency keys when more than one context is registered; their
first registration remains available unkeyed for single-context compatibility. Transport producers
are available only as keyed `IEventEnvelopePublisher` services and must always be resolved by their
context key; producer registration never occupies the unkeyed publisher service. A relay first resolves
its exact context key, then falls back to the required unkeyed application publisher. A transport
consumer always requires the unkeyed application or generated publisher.

In the Catalog database, `CatalogDbContext` owns `messaging.outbox_messages`,
`messaging.transport_messages`, and `messaging.idempotency_keys`; `BrandingDbContext` owns
`branding.outbox_messages` and maps `messaging.transport_messages` with migrations excluded. Catalog
infrastructure chains `AsDefaultOutbox()` for `CatalogDbContext`, so in a host that composes
Catalog and Branding the unkeyed `IIntegrationEventOutbox` is Catalog's whatever the registration
order; Catalog application code enqueues into the Catalog outbox, and Branding code resolves its
outbox by context key. Since SharedKernel `0.1.0-alpha.159.1`, a host with several outbox or
idempotency-store contexts and no chosen default fails when the unkeyed service is resolved instead
of silently binding the first registration.
`CatalogBrandingCoHostedMessagingTests` covers this composition.

Each physical table must have one migrations owner. A context that only reads a shared transport table
may map it for runtime consumption, but its migrations must not create that producer-owned table.
Changing a default mapping is an application migration: scaffold and review the owning context's table
move/rename instead of letting two migration histories create the same table.

### Inbox

Use an inbox when a bounded context consumes integration events from outside its transaction
boundary.

Purpose:

- Deduplicate at-least-once message delivery.
- Store receive and processing status.
- Support retries and diagnostics.

Consumers should use CloudEvents `source` plus `id` or the equivalent typed integration event identity as
the idempotency key. Handler side effects must also be idempotent: use deterministic object keys,
database unique constraints, and upsert-or-skip behavior for externally visible outputs. The inbox guards
message handling, but the handler still owns safe replay behavior if work partially completed before a
retry.

Runtime shape:

- Core idempotency contracts live in `SharedKernel.Idempotency`.
- EF Core provider code lives in `SharedKernel.Idempotency.EntityFrameworkCore`.
- Durable idempotency entries default to `messaging.idempotency_keys`.
- `AddIntegrationEvents<TContext>().WithInbox()` is the integration-event adapter's app-facing startup call for
  consumers that need inbox idempotency. `SharedKernel.Idempotency.EntityFrameworkCore` owns the store,
  entity, and model configuration used by that call.
- Catalog consumes Admin tour-created events through the SharedKernel `IdempotentIntegrationHandler<TIntegrationEvent>`
  when the handler is resolved from DI.
- The idempotency row moves from `Started` to `Completed` after the inner handler succeeds. A
  delivery that fails before completion leaves the row `Started`, and the next delivery runs the handler again.
- The PostgreSQL consumer claims rows with `FOR UPDATE SKIP LOCKED`, lease, and retry metadata. One DI
  scope owns the claimed batch; messages are delivered sequentially through the generated publisher.
  The runtime does not claim per-envelope parallelism.

Recommended columns:

- `message_id`.
- `event_type`.
- `event_version`.
- `source`.
- `subject`.
- `received_at_utc`.
- `processed_at_utc`.
- `status`.
- `attempt_count`.
- `last_error`.
- `payload_hash`.
- `correlation_id`.
- `causation_id`.

## Event Sourcing

Event-sourced aggregates persist state transitions as append-only event streams.

Event-sourced flows should include:

- Stream identity.
- Expected stream version for optimistic concurrency.
- Ordered event sequence numbers.
- Event metadata.
- Projection checkpoints.
- Replay and rebuild paths for read models.

Catalog tours use event sourcing because customer-facing content needs clear versioning, auditability,
and rebuildable projections.

## Runtime Direction

Keep runtime capabilities independently composable:

- Minimal API endpoint registration.
- Mediator command/query handlers.
- Generated domain-event-to-outbox mappings.
- Integration event subscriptions.
- Event-sourced projections.
- Health checks and diagnostics.
- OpenAPI metadata.

Transport adapters should remain replaceable:

- Generated in-process mediator.
- PostgreSQL inbox/outbox.
- CloudEvents HTTP.
- Dapr pub/sub.
- MassTransit.
- Future gRPC.

## Related Documentation

- [ADR-025: Event Source Catalog Tour Presentation](../adr/20260621-event-source-catalog-tour-presentation.md)
- [ADR-040: Branding Module Co-hosting and State Distribution](../adr/20260724-branding-module-co-hosting-and-state-distribution.md)
- [Catalog Bounded Context](../bounded-contexts/Catalog.md)
- [Generated messaging dispatch ownership](../adr/20260719-generated-messaging-dispatch-ownership.md)
- [SharedKernel consumption](../SHAREDKERNEL_CONSUMPTION.md)
