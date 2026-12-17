# Architecture Flows

These source-controlled Mermaid diagrams identify implemented behavior and explicitly mark only future
behavior as planned.

## Admin workflows

### Current implementation

Admin owns operational tour, customer, booking, and payment workflows. The API routes map to
application handlers, handlers enforce cross-aggregate checks through stores, domain aggregates enforce
invariants, and EF Core persists state through the Admin write database.

```mermaid
flowchart LR
    management[Management.Web]
    api[Admin.Api endpoints]
    handler[Admin.Application handler]
    store[Admin store/query service]
    domain[Admin.Domain aggregate]
    db[(PostgreSQL Admin tables)]

    management --> api
    api --> handler
    handler --> store
    handler --> domain
    domain --> handler
    handler --> db
    api --> store
    store --> db
```

Implemented workflow groups:

- Tours: create, update, retire (`DELETE` with the caller's `retirementId`), read the retirement status, list, get by id.
- Customers: create, update, list, get by id, import preview/commit flow.
- Bookings: create, confirm, cancel, complete, delete pending bookings, update notes, update discount,
  update details, and query by tour/customer.
- Payments: the approved financial workflow under `/bookings/{bookingId}/finances` (schedules, quotes, receipts,
  reconciliations, allocations, reversals, refunds); payment status is calculated from the approved schedule and
  the allocations. See [Payments](../payments.md).

Tour creation dispatches `CreateTourCommand` through the generated mediator. `SaveEntities(ct)` invokes
the EF Core domain-event interceptor. The generated exhaustive mapper enqueues
`AdminTourCreatedIntegrationEvent` in the outbox before the command transaction commits.

One mediator pipeline behavior uses `SharedKernel.Mediator.EntityFrameworkCore` to start a read
committed transaction on the Admin write context for commands that return a result. Each command
runs once: two more behaviors around the transaction answer a lost race, and a repeated create,
with a conflict after the rollback. The save raises the version of each changed record, so two commands
that change the same tour, booking or customer cannot both commit; see
[Record versions](../CODING_GUIDELINES.md#record-versions). Handlers call `SaveEntities(ct)` inside the transaction to persist changes and
dispatch domain events. Tour queries use `IQueryService` to project DTOs from the Admin read context.

Each module owns one DbContext registration method that applies all module options inside the actual
provider registration callback. EF Core `ConfigureDbContext<TContext>()` can compose options for
`AddDbContextPool`, but pooled contexts still require registration-time configuration and the repo's
Aspire provider wrappers are clearer when the module owns the final callback. Domain-event
interception should live in a separate package over these EF Core primitives, not in
`SharedKernel.EntityFrameworkCore`.

```mermaid
sequenceDiagram
    participant API as Admin.Api
    participant Sender as Generated mediator
    participant Handler as CreateTourCommandHandler
    participant Store as ITourStore
    participant Tour as Tour aggregate
    participant Context as AdminWriteDbContext
    participant Interceptor as Domain event/outbox interceptor
    participant Outbox as messaging.outbox_messages
    participant Db as Admin PostgreSQL

    API->>Sender: CreateTourCommand
    Sender->>Context: Begin command transaction
    Sender->>Handler: Handle command
    Handler->>Store: IdentifierExists(identifier)
    Handler->>Tour: Tour.Create(definition)
    Tour-->>Handler: Result<Tour>
    Handler->>Context: SaveEntities(ct)
    Context->>Interceptor: Dispatch TourCreatedDomainEvent
    Interceptor->>Outbox: Enqueue AdminTourCreatedIntegrationEvent
    Context->>Db: Save tour and outbox row
    Handler-->>Sender: Result<Guid>
    Sender->>Context: Commit command transaction
    Sender-->>API: Result<Guid>
```

### Current durable boundary

Admin tour creation persists integration events through the EF Core outbox provider. Admin and Catalog
use separate databases, which may share one PostgreSQL server; each database owns its own `messaging`
schema. The Admin relay moves envelopes from `messaging.outbox_messages` into the Admin PostgreSQL
transport table. `Catalog.IntegrationEventWorker` claims a batch with `FOR UPDATE SKIP LOCKED`, keeps one scope
for that batch, processes its messages sequentially, and records lease/retry state. The generated typed
publisher resolves the Catalog handler, whose idempotency wrapper writes Catalog
`messaging.idempotency_keys`.

<!-- doc-fact:admin-catalog-runtime:start -->
- current-runtime: `AddAdminRuntimeBackgroundServices`
- current-runtime: `AddCatalogHostedIntegrationEventTransport`
- current-runtime: `AddCatalogIntegrationEventTransportConsumer`
- current-runtime: `AddCatalogIntegrationEventTransportContext`
- current-runtime: `AddCatalogIntegrationEventWorkerInfrastructure`
- current-runtime: `AddAdminTourIntegrationEventContracts`
- current-runtime: `AddProjectionRunner`
<!-- doc-fact:admin-catalog-runtime:end -->

Tour retirement uses the same outbox in both directions. The retire command commits the tour marker and an
`AdminTourRetiredIntegrationEvent` together. `Catalog.IntegrationEventWorker` withdraws the Catalog tour and writes
`CatalogTourRetirementAppliedIntegrationEvent` to the Catalog outbox; the outbox relay in `Catalog.Api` delivers it to the transport
rows of consumer `admin`, and `Admin.IntegrationEventWorker` records the completion on the Admin tour.

```mermaid
flowchart LR
    retire[Retire tour command]
    adminOutbox[(Admin outbox)]
    catalogWorker[Catalog.IntegrationEventWorker]
    catalogOutbox[(Catalog outbox)]
    adminTransport[(Catalog database transport, consumer admin)]
    adminWorker[Admin.IntegrationEventWorker]
    adminTour[(Admin tour)]

    retire --> adminOutbox
    adminOutbox --> catalogWorker
    catalogWorker --> catalogOutbox
    catalogOutbox --> adminTransport
    adminTransport --> adminWorker
    adminWorker --> adminTour
```

These methods register SharedKernel messaging through `AddIntegrationEvents<TContext>()`. The Admin API chains
`WithOutbox()`, `WithPostgreSqlTransportProducer(...)` and, with its background services, `WithPostgreSqlOutboxRelay()`.
The Catalog worker chains `WithPostgreSqlTransportConsumer(...)` and `WithHostedConsumer()`.

```mermaid
flowchart LR
    adminHandler[Admin handler]
    adminDb[(Admin tables)]
    outbox[(messaging.outbox_messages)]
    relay[Admin outbox relay]
    transport[(Admin PostgreSQL transport)]
    worker[Catalog.IntegrationEventWorker batch consumer]
    inbox[(Catalog messaging.idempotency_keys)]
    catalogConsumer[Catalog consumer]
    catalogEvents[(Catalog event streams)]

    adminHandler --> adminDb
    adminHandler --> outbox
    outbox --> relay
    relay --> transport
    transport --> worker
    worker --> inbox
    inbox --> catalogConsumer
    catalogConsumer --> catalogEvents
```

Admin write-side domain-event dispatch uses SaveChanges interception to write outbox rows in the same
transaction as aggregate changes. Domain events remain on aggregates when SaveChanges fails and are
cleared only after EF reports a successful save.

```mermaid
sequenceDiagram
    participant Handler as Admin command handler
    participant Aggregate as Aggregate
    participant Context as AdminWriteDbContext
    participant Interceptor as SaveChanges interceptor
    participant Dispatcher as Composite domain event dispatcher
    participant Mapper as Generated outbox mapper
    participant Audit as Generated audit handler
    participant Outbox as messaging.outbox_messages
    participant AuditRows as Admin audit records
    participant Db as Admin PostgreSQL

    Handler->>Aggregate: mutate; record domain event
    Handler->>Context: SaveEntities(ct)
    Context->>Interceptor: SavingChanges
    Interceptor->>Dispatcher: Dispatch(domain events)
    Dispatcher->>Mapper: Dispatch mapped domain events
    Mapper->>Outbox: Enqueue serialized integration events
    Dispatcher->>Audit: Dispatch auditable domain events
    Audit->>AuditRows: Add audit records
    Context->>Db: save aggregate rows + outbox rows
    alt save succeeds
        Db-->>Context: commit ok
        Context->>Interceptor: SavedChanges
        Interceptor->>Aggregate: ClearDomainEvents()
    else save fails
        Db-->>Context: rollback / savepoint rollback
        Context->>Interceptor: SaveChangesFailed
        Interceptor-->>Aggregate: leave domain events intact
    end
```

## Catalog event sourcing and projection flows

### Current implementation

Catalog consumes `AdminTourCreatedIntegrationEvent`, appends `CatalogTourDraftCreated`, and projects
the stream into `CatalogTourReadModels`. Management presentation edits and publish/unpublish actions
rehydrate the aggregate, append versioned events, and attempt inline projection. If the append commits
but projection is deferred, the API returns `202 Accepted`; the background projection runner retries
from the unchanged checkpoint.

An Admin retirement closes the same event stream with `CatalogTourRetired`. The retirement handler
writes the public withdrawal marker and queues confirmation in a separate Catalog transaction.
Ordinary projection may still catch up with earlier events, but the withdrawal marker controls
public visibility independently of that projection. A retirement that meets an edit of the same tour
fails on the stream revision. The transport delivers it again after one second, and that delivery
starts from the edited stream.

Catalog can append a gallery order and cover snapshot or record a terminal placement rejection.
Snapshot replay tracks gallery position and stream revision. A rejection advances only the
stream revision. Upload acceptance commits the link between the photo and its tour, and queues the
placement in the same transaction. The link has no order and no cover. The gallery of the tour has
them, and public reads and the photo lists of Management use it.

<!-- doc-fact:catalog-tour-events:start -->
- current-event: `CatalogTourDraftCreated`
- current-event: `CatalogTourGalleryChanged`
- current-event: `CatalogTourGalleryIntentRejected`
- current-event: `CatalogTourPresentationChanged`
- current-event: `CatalogTourPublished`
- current-event: `CatalogTourUnpublished`
- current-event: `CatalogTourRetired`
<!-- doc-fact:catalog-tour-events:end -->

<!-- doc-fact:catalog-tour-projection-events:start -->
- projection-event: `CatalogTourDraftCreated`
- projection-event: `CatalogTourGalleryChanged`
- projection-event: `CatalogTourGalleryIntentRejected`
- projection-event: `CatalogTourPresentationChanged`
- projection-event: `CatalogTourPublished`
- projection-event: `CatalogTourUnpublished`
<!-- doc-fact:catalog-tour-projection-events:end -->

```mermaid
sequenceDiagram
    participant Event as AdminTourCreatedIntegrationEvent
    participant Idem as IdempotentIntegrationHandler (SharedKernel)
    participant Keys as messaging.idempotency_keys
    participant Handler as AdminTourCreatedIntegrationHandler
    participant Aggregate as CatalogTour.CreateDraft
    participant Store as IEventStore
    participant Management as Management mutation
    participant Runner as ProjectionRunner (SharedKernel)
    participant Projection as CatalogTourReadModelProjection
    participant ReadModel as ICatalogTourReadModelStore

    Event->>Idem: Handle(event)
    Idem->>Keys: TryStart(source + event id)
    Idem->>Handler: Handle(event) when idempotency starts
    Handler->>Aggregate: Create draft
    Aggregate-->>Handler: CatalogTourDraftCreated
    Handler->>Store: Append(stream, NoStream, events)
    Management->>Store: Load stream and expected version
    Management->>Aggregate: Edit, publish, or unpublish
    Aggregate-->>Management: Versioned Catalog tour event
    Management->>Store: Append(stream, expected version, events)
    Management->>Projection: Attempt inline projection
    Runner->>Store: LoadAfter(checkpoint, 100)
    Runner->>Projection: Apply(envelope)
    Projection->>ReadModel: UpsertDraft(...)
    Idem->>Keys: Complete(source + event id)
    Runner->>Runner: Save projection checkpoint
```

Current runtime behavior:

- `CatalogTour` applies draft creation, presentation change, publish, and unpublish events.
- Management presentation and publication mutations append to the tour stream with optimistic
  expected-version checks.
- Public endpoints read only rows marked `IsPublished` from the read model.
- `Catalog.IntegrationEventWorker` hosts PostgreSQL transport consumption, background projection execution,
  and media reconciliation. A claimed transport batch shares one DI scope and is processed sequentially.
- A committed mutation with deferred projection returns `202 Accepted` and a management-detail
  `Location`; background projection retries it.
- `CatalogTelemetry` emits OpenTelemetry activities and counters around integration event handling,
  idempotency decisions, tour stream updates, and projection batches.

### What the tour streams can rebuild

The read models of the tour presentation, its publication, and the gallery order and cover are rebuildable
from the Catalog tour streams. The photos and their association with a tour are media metadata in other
tables, so the streams alone cannot rebuild the complete visual presentation.

```mermaid
flowchart TB
    edit[Management presentation edit]
    command[Catalog presentation service]
    aggregate[CatalogTour aggregate]
    events[(event_sourcing.events)]
    projector[Projection runner]
    managementRead[(Management read model)]
    publicRead[(Published public read model)]
    publicWeb[Public.Web]

    edit --> command
    command --> aggregate
    aggregate --> events
    events --> projector
    projector --> managementRead
    projector --> publicRead
    publicWeb --> publicRead
```

## Public content localization and review flows

### Current implementation

Catalog owns editable public content for `en-US` and `pt-BR` variants. The current API lets management
clients list, get, and upsert content entries. The domain marks entries as `ReviewRequired` when any
variant has `RequiresHumanReview`; `Publish()` blocks publication while review is required.

```mermaid
sequenceDiagram
    participant Editor as Management.Web editor
    participant API as Catalog.Api
    participant Content as EditablePublicContent
    participant Store as IPublicContentStore
    participant Db as PublicContent tables

    Editor->>API: GET /catalog/public-content/{**key}
    API-->>Editor: PublicContentDto + ETag
    Editor->>API: PUT /catalog/public-content/{**key} + If-Match
    API->>Content: Create(key, sourceLanguage, variants)
    Content-->>API: Draft or ReviewRequired state
    API->>Store: GetContent(key)
    alt no stored entry and no If-Match
        API->>Store: AddContent(content)
    else If-Match names the stored version
        API->>Content: ReplaceWith(content)
        API->>Store: UpdateContent(content)
    else
        API-->>Editor: 409, 412 or 428, nothing stored
    end
    Store->>Db: PublicContent + variants, guarded by the version
    API-->>Editor: PublicContentDto + new ETag
```

Current behavior:

- Supported variants are explicit: `en-US` and `pt-BR`.
- Both variants are required for each editable content entry.
- Machine-translated or AI-assisted content is represented by `RequiresHumanReview` on the variant.
- Public content tables persist entries and variants.
- Management-facing routes use `/catalog/public-content/{**key}` so stable content keys can contain
  path separators.
- Public reads use `GET /public/catalog/content/{**key}` and return published content only, selecting
  the requested approved language variant with fallback behavior.
- Upsert publishes immediately when no variant requires review; otherwise content remains
  review-required.

### Planned/evolving

Explicit review approval and manual publish endpoints are planned/evolving. Do not assume automatic
translation or auto-approval until those slices exist.

```mermaid
flowchart LR
    draft[Draft localized variants]
    review[Human review]
    publish[Publish when no review required]
    published[(Published content)]
    publicWeb[Public.Web]

    draft -->|RequiresHumanReview=true| review
    draft -->|RequiresHumanReview=false| publish
    review -. planned approval endpoint .-> publish
    publish --> published
    publicWeb -->|published-only read| published
```

## Branding settings rendering flow

### Current implementation

Catalog.Api hosts the Branding module, which uses validation from `SharedKernel.Branding` and
owns persistence, endpoints, defaults, authorization, and cache invalidation. It keeps a separate
`BrandingDbContext` and `branding` schema in the Catalog physical database. DTO, client, and route
types belong to the ViajantesTurismo Branding module.

```mermaid
sequenceDiagram
    participant Editor as Management.Web branding editor
    participant API as Catalog.Api hosting the Branding module
    participant Core as SharedKernel.Branding
    participant Store as Branding settings store
    participant Public as Public.Web

    Editor->>API: Save Branding settings
    API->>Core: Validate brand name, palette, typography, logo URI
    Core-->>API: Valid settings or validation errors
    API->>Store: Persist ViajantesTurismo Branding settings
    API-->>Editor: Saved settings or validation problem
    Public->>API: Read public Branding DTO
    API-->>Public: Safe brand name, logo URI, CSS-variable values
```

Current rendering rules:

- `SharedKernel.Branding` owns pure validation/normalization for brand name, logo URI, palette, and
  typography; ViajantesTurismo owns the HTTP contract and route surface.
- Management.Web uses the tokens as functional editable configuration; Public.Web uses them for richer
  customer-facing presentation.
- No arbitrary user-editable CSS is accepted. Editors choose constrained values; Public.Web renders
  fixed CSS custom-property names with validated values.
- Preview, review, scheduled publish, and approval workflows are deferred until implemented.

### State distribution

Branding remains a logical module hosted by Catalog.Api. A write commits current state,
an immutable full-state revision, and a Branding-owned outbox event in one transaction. The event
is `BrandingSettingsChangedIntegrationEvent` and carries a non-empty source epoch, positive source revision, and
complete immutable document snapshot. `Admin.IntegrationEventWorker` applies it through an Admin inbox to a
local Admin projection; Admin API never calls Catalog HTTP or reads the Catalog database for Branding.
Admin document generation, regeneration, and payment instructions fail closed (`503`, audit reason
`BrandingUnavailable`) while the projection is missing or `Recovering`.

```mermaid
flowchart LR
    management[Management.Web]
    public[Public.Web]
    catalogHost[Catalog.Api host]
    brandingModule[Branding ASP.NET/application module]
    current[(Branding current state)]
    revisions[(Append-only full-state revisions)]
    outbox[(branding.outbox_messages)]
    relay[Branding outbox relay]
    transport[(Catalog DB messaging.transport_messages\nConsumerName = admin)]
    worker[Admin.IntegrationEventWorker]
    adminInbox[(Admin Branding inbox + watermark)]
    adminProjection[(Admin Branding projection)]
    adminApi[Admin.Api]

    management -->|GET ETag / PUT If-Match; uncached| catalogHost
    public -->|60s fresh / 300s stale public HTTP| catalogHost
    catalogHost --> brandingModule
    brandingModule -->|one transaction| current
    brandingModule -->|one transaction| revisions
    brandingModule -->|full snapshot + revision| outbox
    outbox --> relay
    relay -->|atomic transport insert + outbox PublishedAt| transport
    transport -->|claim + lease| worker
    worker -->|Admin transaction| adminInbox
    adminInbox --> adminProjection
    worker -->|ProcessedAt after Admin commit| transport
    adminApi --> adminProjection
```

Delivery rules:

- No Branding integration event predates `BrandingSettingsChangedIntegrationEvent`, and every valid event has a
  positive revision. A document row may have a null Branding revision when no revision was captured for its snapshot.
- Within one source epoch, a higher revision replaces the Admin projection; older/duplicate revisions
  are acknowledged. A new epoch requires audited recovery rather than an implicit switch.
- Relay enqueue and outbox `PublishedAt` commit atomically. The worker commits Admin
  inbox/projection/watermark before transport `ProcessedAt`; a crash between those commits redelivers
  idempotently after lease expiry.
- Retry is finite. Exhausted transport rows enter visible poison state; audited replay retains the
  immutable envelope and remains guarded by inbox identity and epoch/revision comparison.
- Reseed gates ordinary traffic in `Recovering`; a persisted authorization lets only the exact reseed
  outbox and transport row use a one-shot publish/claim/delivery lane. It rotates source epoch for a
  source rewind and commits inbox, full projection, watermark, old/new audit, and return to `Ready`
  atomically.
- Management uses RFC 9110 strong ETag/`If-Match`: missing returns 428, malformed syntax 400, a valid
  false condition 412, and `*` succeeds for the existing singleton. Failed preconditions are not
  blindly retried. Normalized successful `PUT` omits `ETag`; Management refreshes it with `GET`.
- This is event-carried state transfer, not event sourcing. No projection framework, distributed cache,
  SignalR, SSE, WebSockets, HTTP/3 requirement, or ordinary API-to-API HTTP is introduced.

## Media, gallery, and image metadata flows

### Current implementation

Catalog owns customer-facing image metadata and tour associations. Binary storage remains outside the
Catalog aggregate; Catalog stores object keys internally alongside reviewed alt text or explicit
decorative-image decisions, captions, localized accessibility review state, attribution, tags, ordering,
cover-image flags, processing status, and responsive variants. Public contracts expose only image IDs and
rendition metadata.

```mermaid
flowchart LR
    management[Management.Web media editor]
    api[Catalog.Api]
    store[IPublicMediaImageStore]
    db[(PublicMediaImages tables)]
    mapper[MapTour]
    dto[CatalogTourDto.Images]
    publicWeb[Public.Web gallery]

    management --> api
    api -->|POST /catalog/tours/{id}/images| store
    store --> db
    api -->|GET /catalog/tours/{id}/images| store
    api --> mapper
    mapper --> dto
    publicWeb --> dto
```

Current constraints visible in contracts:

- Public image contracts contain image IDs and rendition dimensions/types, never storage keys or storage
  URIs.
- Public images require reviewed default accessibility text: non-empty `AltText` or an explicit
  decorative-image decision.
- `Caption` is optional and length-limited.
- AI-assisted accessibility drafts are generated through a SharedKernel LiteLLM-compatible adapter and
  are review-required by default.
- Public tour endpoints filter images to `Ready` processing status and reviewed accessibility text.
- Media object reconciliation scans deterministic `media/` object keys, reports missing references and
  orphaned objects, applies a grace period for in-flight work, and retries deletion failures on later runs.

### Current asynchronous processing

Upload intake validates, scans, probes, and stores the original object before atomically persisting media
metadata with `MediaImageOriginalStoredIntegrationEvent` in the Catalog outbox. The Catalog API outbox
relay dispatches the event to an idempotent in-process consumer. Processing creates deterministic thumbnail,
icon, AVIF, WebP, and JPEG variants keyed by media id, processing version, variant name, and format, then
records ready/failed status and responsive metadata. Reconciliation reports missing references and
orphaned objects.

```mermaid
flowchart TB
    upload[Media upload intake]
    asset[(Stored original media object)]
    outbox[(Catalog integration outbox)]
    inbox[(Idempotent media consumer)]
    processor[Media image processor]
    variants[(Deterministic public variants)]
    metadata[Catalog image metadata]
    ai[LiteLLM-compatible AI alt text and caption draft]
    eval[AI output evaluation planned]
    telemetry[OpenTelemetry metrics planned]
    grafana[Grafana dashboards planned]
    review[Alt text/caption review]
    tourRead[(Published tour read model)]
    publicRead[Catalog public-read composition]
    galleryProjection[Event-sourced gallery projection planned]
    publicWeb[Public.Web gallery]

    upload --> asset
    upload -->|save original-stored event| outbox
    outbox --> inbox
    inbox -->|first source+id wins| processor
    asset --> processor
    processor --> variants
    processor -->|processing status + variant metadata| metadata
    metadata --> ai
    ai -->|review-required draft| review
    ai -. generation metrics .-> telemetry
    eval -. quality metrics .-> telemetry
    review -. approval/edit/reject metrics .-> telemetry
    telemetry -. dashboards .-> grafana
    metadata -->|requires alt text| review
    review -->|persist approved text| metadata
    metadata --> publicRead
    tourRead --> publicRead
    metadata -. gallery changes planned .-> galleryProjection
    galleryProjection -. future read input .-> publicRead
    publicRead --> publicWeb
```

Remaining design points:

- Whether gallery metadata changes become Catalog tour events or a separate media stream.
- Evaluation rubric and golden fixture shape for AI-generated accessibility text.
- Grafana dashboard panels for generation quality, review outcomes, and publication blockers.
- Policy for optional geolocation context and future storage adapters.

## References

- [Architecture overview](README.md)
- [Catalog bounded context](../bounded-contexts/Catalog.md)
- [Events and messaging](../domain/EVENTS_AND_MESSAGING.md)
- [Aggregates](../domain/AGGREGATES.md)
- [Domain validation](../DOMAIN_VALIDATION.md)
- [ADR-020: Web Frontends by Audience, Not by Bounded Context](../adr/20260523-web-frontends-by-audience-not-by-bounded-context.md)
- [ADR-021: Catalog Bounded Context for Public Tour Presentation](../adr/20260621-catalog-bounded-context-for-public-tour-presentation.md)
- [ADR-025: Event Source Catalog Tour Presentation](../adr/20260621-event-source-catalog-tour-presentation.md)
- [ADR-040: Branding Module Co-hosting and State Distribution](../adr/20260724-branding-module-co-hosting-and-state-distribution.md)
