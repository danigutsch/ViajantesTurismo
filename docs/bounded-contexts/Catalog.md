# Catalog Bounded Context

The Catalog bounded context owns customer-facing tour presentation for public discovery and public
website experiences.

Catalog does not own Branding changes. `SharedKernel.Branding` supplies pure validation and
normalization; the ViajantesTurismo Branding module owns its contracts, application behavior,
permissions, `branding` schema, outbox, and rendering contract. Catalog.Api is the accepted
process host, not the Branding domain or data owner. It is nevertheless one process/credential blast
radius; schema and DbContext separation do not provide process isolation.

## Context Overview

**Domain:** Customer-facing tour catalog and publication
**Teams:** Marketing, operations, content editing
**Primary Users:** Website visitors, customers, content editors

Catalog is downstream of Admin for selected operational tour facts, but it owns its own public
presentation model.

## Responsibilities

- **Published tour presentation** - Maintain customer-facing tour titles, summaries, descriptions,
  hero images, galleries, itinerary content, SEO metadata, and call-to-action links.
- **Publication workflow** - Track draft, published, unpublished, and archived customer-facing
  states.
- **Public read models** - Provide optimized projections for public listing and detail pages.
- **Management editing** - Provide management-facing APIs for editing public presentation content.
- **Versioned content history** - Store customer-facing changes as event streams for replay,
  diagnostics, and projection rebuilds.
- **Editable public website content** - Own business-editable website text and SEO content for
  English and Brazilian Portuguese variants.
- **Branding relationship** - In ADR-040's accepted target, Catalog.Api composes the
  independent Branding ASP.NET module; Catalog domain and application code do not absorb Branding
  behavior or data ownership.

## Bounded Context Map

### Upstream Dependencies

- **Admin** - Publishes integration events for selected operational tour changes such as tour
  creation and retirement. The Admin worker applies the Branding settings that Catalog.Api publishes.

### Downstream Consumers

- **Public.Web** - Reads published Catalog projections for the customer website.
- **Management.Web** - Edits Catalog presentation fields through typed Catalog clients.
- **Search/Marketing integrations** (future) - May consume Catalog projections or integration
  events.

## Relationship to Admin

Admin owns operational tour management, booking lifecycle, customer records, pricing operations,
capacity, and payment workflows. Catalog owns customer-visible presentation of tours.

Admin-to-Catalog synchronization uses explicit integration events. Catalog must not reference Admin
implementation projects or reuse the Admin `Tour` aggregate as its public website model.

Example flow:

```text
Admin creates a Tour
Admin publishes AdminTourCreatedIntegrationEvent
Catalog consumes the event
Catalog creates a draft CatalogTour event stream
Management.Web edits customer-facing content
Catalog publishes projections
Public.Web renders published tours
```

Current runtime notes:

- Admin maps a tour-created domain event into `AdminTourCreatedIntegrationEvent` during `SaveChanges`
  and commits it with the Admin outbox row.
- The Admin relay writes the Admin PostgreSQL transport table. `Catalog.IntegrationEventWorker` claims batches,
  invokes the generated typed Catalog publisher, and applies Catalog inbox/idempotency before appending
  `CatalogTourDraftCreated`. The worker also hosts Catalog background projection execution.
- Admin and Catalog use separate databases, which may share one PostgreSQL server. Each database owns
  its own `messaging` schema and migrations.

See [Architecture flows](../architecture/FLOWS.md#catalog-event-sourcing-and-projection-flows)
for current and planned event-sourcing diagrams.

## Aggregate Model

### CatalogTour

**Purpose**: Own the customer-facing versioned presentation of one tour.

Expected root:

- `CatalogTour : EventSourcedAggregateRoot<CatalogTourId>`

Expected data:

- Admin tour id reference.
- Identifier copied from Admin.
- Slug.
- Title.
- Summary.
- Description.
- Hero image URL.
- Gallery items.
- Itinerary content.
- SEO title and description.
- Publication status.
- Display date information.
- Customer-facing call-to-action links.

Expected invariants:

- Slug must be non-empty, URL-safe, and unique within Catalog.
- Published tours require title, summary, slug, and minimum public content.
- Archived tours cannot be published without explicit reactivation.
- The description and the itinerary keep their lines, with one blank line between paragraphs.
- Public detail projections are built from published Catalog state only.

Current implementation:

- `CatalogTour` creates and applies `CatalogTourDraftCreated`, `CatalogTourPresentationChanged`,
  `CatalogTourPublished`, `CatalogTourUnpublished`, `CatalogTourGalleryChanged`,
  `CatalogTourGalleryIntentRejected`, and `CatalogTourRetired`.
- Unpublished management presentation edits and explicit publish/unpublish transitions append to the
  tour stream; projections update `CatalogTourReadModels` for management and public reads.
- Mutations attempt inline projection. A committed mutation whose projection is deferred returns
  `202 Accepted`; the projection runner retries it from the unchanged checkpoint.
- Public tour DTO images are populated from Catalog media metadata and include only images whose
  processing and accessibility-review status is ready.

### Slug Policy

Catalog owns public tour slugs because they are part of the customer-facing URL contract. Slug
generation and validation should stay in Catalog domain/application code until another maintained
bounded context needs the same rules.

Initial slug rules:

- Slugs are required for published tours.
- Slugs are lowercase ASCII path segments using `a-z`, `0-9`, and single hyphens.
- Whitespace and separator runs collapse to one hyphen.
- Leading and trailing hyphens are removed.
- Accented Latin letters normalize to their ASCII base letter when practical.
- Slugs must not exceed the Catalog contract maximum length.
- Slugs are unique within Catalog published and draft tour records.
- Draft creation uses the normalized Admin identifier when available and an id-based fallback when
  that initial slug is already owned.
- The unique `CatalogTourStreams.Slug` index decides who has a slug. A trigger writes the slug in the
  transaction that appends the event, so an event that takes the slug of another tour is not committed.
  An edit then fails with `409` and the code `tour_slug_in_use`, and a new draft tour uses the id-based fallback.
- The index on `CatalogTourReadModels.Slug` is not unique. Two rows can share a slug while a projection
  is behind, and public reads show the tour that took the slug last.
- The expected stream revision protects concurrent edits of one tour.
- Published tours must be unpublished before presentation edits, including slug changes.

Keep conventional UI labels and unrelated URL helpers out of this model. If future CMS or media
features need identical URL-safe identifier rules, create a focused SharedKernel extraction issue
after the second real caller exists.

### EditablePublicContent

**Purpose**: Own business-editable public website text that is not a conventional UI label.

Expected data:

- Stable content key, such as a page or section identifier.
- Source language entered by the editor.
- English (`en-US`) content variant.
- Brazilian Portuguese (`pt-BR`) content variant.
- Publication state: draft, review required, or published.
- SEO title, meta description, and social sharing summary where those are business content.

Initial rules:

- Both supported language variants are modeled explicitly.
- The English slot must contain `en-US`, and the Brazilian Portuguese slot must contain `pt-BR`.
- The editor source language must be one of the supported languages.
- AI-generated or machine-translated variants are marked as requiring human review.
- Content with any review-required variant starts in review-required state.
- Content can move to published only after no variant requires human review.
- Published rendering must use published content only.
- Conventional labels such as About and Gallery stay in code or localization resources unless a
  business-editing need appears.

The initial domain model is `EditablePublicContent` with `PublicContentVariant` values. Management
editor persistence, management API routes, and published-only public read routes are implemented.

Current implementation:

- `EditablePublicContent` and `PublicContentVariant` are implemented in Catalog domain.
- `PublicContent` and `PublicContentVariants` are persisted by Catalog infrastructure.
- `GET /catalog/public-content-overview` (paged), `GET /catalog/public-content/{**key}`, and
  `PUT /catalog/public-content/{**key}` are implemented as management-facing routes.
- The `PUT` creates an entry, or updates the stored one. See [Edits of public content](#edits-of-public-content).
- `GET /public/catalog/content/{**key}` is implemented as a published-only public route with approved
  language-variant selection.
- Explicit review approval and manual publication endpoints are still planned/evolving.

#### Edits of public content

The editor chooses the `id` of a new entry and sends it without `If-Match`. `GET /catalog/public-content/{**key}` and the
`PUT` return the version of the entry as a strong `ETag`. A `PUT` of a stored entry replaces all its values, so it requires
`If-Match` with that entity tag.

| Status | Problem code | Meaning |
| --- | --- | --- |
| `409 Conflict` | `content_key_in_use` | Another entry uses the key. |
| `409 Conflict` | `content_key_cannot_change` | The `id` is stored under another key. |
| `409 Conflict` | `already_created` | Another request with the same `id` created the entry at the same moment. |
| `428 Precondition Required` | `precondition_required` | The entry is stored, and `If-Match` is missing. |
| `400 Bad Request` | `invalid_if_match` | `If-Match` is not `*` or a list of entity tags. |
| `412 Precondition Failed` | `precondition_failed` | The entry changed after the read, another save came first, or no entry is stored. |

Nothing is stored in all these cases.

See [Architecture flows](../architecture/FLOWS.md#public-content-localization-and-review-flows)
for the localization and review flow.

### Media and Gallery Metadata

Current implementation:

- `CatalogTourImageDto` defines public image metadata with an image identifier, reviewed `AltText` or an
  explicit decorative-image decision, optional `Caption`, responsive rendition metadata, ordering, and
  cover-image data.
- `CatalogTourDto.Images` is populated on management and public tour responses.
- `POST /catalog/tours/{id}/images` accepts validated multipart uploads and creates Catalog-owned image
  metadata and tour associations under the required `imageId` that the caller chose; `GET /catalog/tours/{id}/images` returns management metadata without
  storage keys or storage URIs.
- `POST /catalog/media/images/{id}/accessibility-draft` uses the SharedKernel LiteLLM-compatible image
  text generator to create review-required alt text/caption drafts from stored image bytes plus optional
  editorial context and trusted geolocation metadata.
- A draft or a review requires `If-Match` with the entity tag of `GET /catalog/media/images/{id}`. See
  [Changes by others](../media-accessibility-review.md#changes-by-others).
- Public endpoints expose only images whose default accessibility text is reviewed and either non-empty
  or explicitly decorative.
- The public gallery has a localized album index and a page for each published tour album. Catalog
  projects existing photo placements into SharedKernel albums and serves up to 24 cards or photos
  per page. An album needs 1–500 eligible photos to appear. The chosen cover appears when eligible
  in the requested language. The first eligible photo is the fallback.
- Gallery photos require processed renditions and reviewed default accessibility text. A reviewed
  Portuguese translation supplies the Portuguese alt text and caption. Missing translations use the
  reviewed English text. Photos with a pending Portuguese translation are omitted on Portuguese
  gallery pages until reviewed. Album titles use the existing Catalog presentation and its default
  language, en-US.
- Media object reconciliation compares deterministic `media/` storage keys with live Catalog metadata,
  reports missing and orphaned objects, preserves recent orphans during a grace period, and deletes
  eligible orphaned objects from the integration-event worker.

### Photo credits

Owner defaults, pending owner review.

- **Rights actors.** Only `Admin` records, approves, publishes and withdraws a photo credit, through the
  `catalog.photo-rights` permission. `Operator` gets `403`. One administrator may complete every step; no
  second reviewer is required.
- **Scope.** A photo has at most one credit. It applies wherever the photo appears in the Gallery, not per
  tour placement.
- **Public fields.** Only the credit name (with an optional person or organization kind), the license kind
  and terms address, the source address and the approved original work title reach public output. Copyright
  notices, credit lines and modification notices are not published.
- **Original title.** `WorkTitle` is the title supplied by the photo's source. Public Web shows it in a
  `<cite>` inside the credit details, separate from the localized caption or alternative text that labels the
  photo.
- **Retained data.** Catalog keeps the reviewed fields, the review state and an append-only audit record per
  change: operation, opaque administrator subject identifier and time. Proof of permission and other private
  evidence stay outside Catalog.
- **Lifecycle.** `PUT /catalog/media/images/{id}/credit` records or revises a credit, and revising returns it to
  `Recorded`. `POST .../approve`, `.../publish` and `.../withdraw` move it through `Approved`, `Published` and
  `Withdrawn`. `GET` returns the credit with its audit history. A wrong-state transition is `409`
  with a code of [its own](#conflict-codes).
- **Versions.** Each answer that contains the credit returns its version as a strong `ETag`. `PUT` records the first credit
  without `If-Match`. A `PUT` of a recorded credit and every transition require `If-Match` with that entity tag, so an
  administrator never approves or publishes fields that someone else changed after the read. The answers are `428`, `400` and
  `412` as for [public content](#edits-of-public-content). Of two first credits at the same moment, one is stored and the other
  answers `409` with the code `concurrency_conflict`. The **Photo credits** page then shows the current credit and keeps the typed text.
- **Withdrawal.** Withdrawing removes the credit from the next Gallery response, because those responses are
  `no-store`. The photo stays published, the audit history is kept, and the credit can be recorded again.

The album page renders each published credit with the SharedKernel `PhotoCredit` disclosure in the photo's
caption. It renders matching Schema.org `ImageObject` metadata through `PhotoLicenseJsonLd`, addressed by the
photo's public rendition under the canonical origin. Both come from the same validated `ContentAttribution`.
A credit that fails validation is left out of both. Album covers in the Gallery index and tour pages carry no
visible credit. The Management **Photo credits** page lists a tour's photos and runs the workflow, and only
administrators see its link.

Planned/evolving:

- Binary storage/upload remains an adapter concern outside the Catalog aggregate.
- Upload processing runs asynchronously after original storage: `MediaImageOriginalStoredIntegrationHandler`
  creates the public variants from the stored original.
- Quality evaluation remains future work; the Catalog model already enforces review-required generated
  drafts before publication.
- Grafana-visible observability for generation, evaluation, review outcomes, and publication blockers
  remains future work.
- Geolocation policy for supplied generation context remains future design work.

See [Architecture flows](../architecture/FLOWS.md#media-gallery-and-image-metadata-flows)
for the media/gallery flow.

### Gallery permission and publication

An editor with the Catalog write permission changes the photos of a draft. Photos of a published tour also need the
publication permission, and the check and the save run without a lock:

1. `CatalogGalleryMutationGuard` reads the tour stream. It refuses an editor who cannot publish when the tour is published
   or its projection is behind. Otherwise it returns a `GalleryEditPermit` with the revision of the last event that
   published, unpublished or retired each tour.
2. The save of the photo updates the `CatalogTourStreams` row of each tour on the condition that `PublicationRevision`
   still has that value. The trigger on `event_sourcing.events` writes this column in the transaction of the append.

When the publication commits first, the save finds another revision, stores nothing and answers `409`. The retry runs the
permission check again. When the save runs first, the publication waits for its commit and then includes the saved photo.
Photo saves for the same draft do not conflict with each other through this column.

## Conflict codes

Every `409` of the Catalog API is a problem response with a `code`, and nothing is stored. A lost race always has the same
code, so a client can ask the person to look at the current values and to try again. The other codes name the rule that
refused the change. [Edits of public content](#edits-of-public-content) lists the codes of content entries.

| Problem code | Meaning |
| --- | --- |
| `concurrency_conflict` | Another change of the tour, its publication or its gallery, or another first credit of a photo, was stored first. |
| `already_created` | The identifier that the caller chose already names a record. |
| `tour_slug_in_use` | Another tour has the slug. |
| `tour_published` | The presentation of a published tour cannot change. |
| `tour_retired` | The tour is retired. |
| `gallery_placement_pending` | An accepted placement of photos is not applied yet. |
| `content_credit_not_awaiting_approval` | Only a recorded credit can be approved. |
| `content_credit_not_approved` | Only an approved credit can be published. |
| `content_credit_withdrawn` | The credit is already withdrawn. |

## Event Sourcing

Catalog tours use append-only event streams.

Implemented domain events:

- `CatalogTourDraftCreated`.
- `CatalogTourPresentationChanged`.
- `CatalogTourPublished`.
- `CatalogTourUnpublished`.
- `CatalogTourRetired`, which closes the stream of a retired tour.
- `CatalogTourGalleryChanged` and `CatalogTourGalleryIntentRejected`, described below.

Gallery events:

- `CatalogTourGalleryChanged` is committed by the revision-guarded application command and
  replayed into the tour read model. A new tour starts with an empty gallery, and public reads use
  the tour's applied authored snapshot.
- The guarded placement queue saves the authored snapshot and its wake-up in the Catalog database
  transaction. Wake-ups drain the per-tour journal in order. The gallery event stores the intent
  sequence and identity for safe replay after a committed append. Each newly accepted Catalog
  upload also records one photo append and a placement wake-up in its upload transaction.
  An upload with the content of an existing image reuses it, and a repeat with the same image ID is a conflict. Upload appends preserve an authored cover.
- Editor snapshot admission checks both the event stream revision and the latest accepted journal
  sequence. It waits for earlier accepted placement to apply before another snapshot can be submitted.
  A unique index on the tour and the sequence accepts one of two snapshots that were made from the same
  gallery, and the other answers `409`. A draft-only change blocked by actual publication records
  `CatalogTourGalleryIntentRejected` and advances the durable journal without changing placement.
  A stale public projection remains retryable. The existing retirement event closes pending wakes
  for that tour and keeps its stream closed.
- The management `GET /api/v1/catalog/tours/{id}/gallery-editor` returns the committed authored
  snapshot, stream and projection revisions, accepted and resolved placement sequences, the
  current caller's edit permission, and the album's photo limit.
  The caller can ask for a specific accepted outcome by supplying `placementSequence`. Without
  a sequence, the response includes the latest accepted outcome when one exists. The endpoint
  uses the existing Catalog read policy and no-store response policy.
- The management `POST /api/v1/catalog/tours/{id}/gallery-editor/options` searches photos linked
  to the specified tour under the existing Catalog read policy. The query returns at most
  24 choices and their match count. An optional set of selected IDs supports loading a chosen
  page and searching for a cover within the editor's current selection. Choices expose only a
  label and one ready preview rendition, using the Management media proxy for the image.
  The photos of the applied gallery come first, in its order, and the other photos follow in the
  order of their upload. The photo list and the review queue of the tour use the same order.
- The management `PUT /api/v1/catalog/tours/{id}/gallery-editor` accepts the editor's complete
  photo order and optional cover using the observed stream revision and accepted placement
  sequence. Catalog write permission is required, and edits to a published tour also require
  Catalog publication permission. An accepted write returns 202 and a location for the
  specific queued outcome. While a placement waits for replay, the public album, tour cover
  and rendition authorization use the last applied placement. A photo must still be linked,
  processed and reviewed. A direct rendition is available if any visible tour still includes
  that photo. An explicitly empty authored album removes its public placement without deleting
  the media asset.

Projection types:

- Management editor read model.
- Public tour listing read model.
- Public tour detail read model.
- Optional search/filter read model.

Projection consistency:

- Use inline projections when the read model must update with the same transaction as the event
  append.
- Use asynchronous projections later for heavier public/search/gallery views.

## Integration Events Consumed

Current Admin event contracts with Catalog consumer coverage:

- `AdminTourCreatedIntegrationEvent`.
- `AdminTourRetiredIntegrationEvent`.

Catalog also consumes its own `MediaImageOriginalStoredIntegrationEvent` and
`CatalogGalleryPlacementQueuedIntegrationEvent` through the same worker. It publishes
`CatalogTourRetirementAppliedIntegrationEvent` back to Admin.

Catalog consumers must be idempotent. The consumer wrapper uses `IIdempotencyStore`; the
`SharedKernel.Idempotency.EntityFrameworkCore` provider maps durable entries to Catalog's
`messaging.idempotency_keys`. PostgreSQL ingress claims with `FOR UPDATE SKIP LOCKED`, lease, and retry
state. One worker scope owns a claimed batch and its generated publisher. Messages are passed
sequentially; each envelope gets an asynchronously disposed child scope that resolves the closed typed
handler, preserving Catalog's idempotency decorator boundary.

## Persistence

Catalog and Admin use separate PostgreSQL databases. Those databases may share one PostgreSQL server,
but each bounded context owns its own schemas, tables, and migration history.

Expected tables:

- `event_sourcing.event_streams`.
- `event_sourcing.events`.
- `event_sourcing.projection_checkpoints`.
- `messaging.idempotency_keys` for integration-event delivery guards.
- `messaging.outbox_messages` for Catalog media integration events and relay retry state.
- Catalog read-model tables for management and public projections.

## API Surface

Management-facing endpoints should edit customer-facing presentation data only.

Current management endpoints:

- `GET /catalog/tours`.
- `GET /catalog/tours/{id}`.
- `PUT /catalog/tours/{id}/presentation`.
- `POST /catalog/tours/{id}/publish`.
- `POST /catalog/tours/{id}/unpublish`.

Public-facing endpoints should return published projections only.

Initial public endpoints:

- `GET /public/catalog/tours`.
- `GET /public/catalog/tours/{slug}`.

The public list uses `TourSummaryDto`, while the detail endpoint uses `TourDetailsDto`. Both are
separate from management `CatalogTourDto` and expose published projections only. The detail contract
adds description, itinerary, SEO metadata, reviewed images, and `UpdatedAt`; the summary contract
contains title, slug, summary, reviewed images, and `UpdatedAt`.

## Related Documentation

- [ADR-021: Catalog Bounded Context for Public Tour Presentation](../adr/20260621-catalog-bounded-context-for-public-tour-presentation.md)
- [ADR-025: Event Source Catalog Tour Presentation](../adr/20260621-event-source-catalog-tour-presentation.md)
- [ADR-020: Web Frontends by Audience, Not by Bounded Context](../adr/20260523-web-frontends-by-audience-not-by-bounded-context.md)
- [ADR-040: Branding Module Co-hosting and State Distribution](../adr/20260724-branding-module-co-hosting-and-state-distribution.md)
- [Events and Messaging](../domain/EVENTS_AND_MESSAGING.md)
- [Branding](../branding.md)
