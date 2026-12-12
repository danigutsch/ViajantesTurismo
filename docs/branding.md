# Branding

Branding is an independent logical module used by Management.Web, Public.Web, and Admin document
generation. It is co-hosted in `ViajantesTurismo.Catalog.Api` without moving it into the
Catalog bounded context.

<!-- doc-fact:branding-architecture:start -->
- current-decision: `admin-local-projection`
- current-decision: `app-owned-contracts`
- current-decision: `atomic-reseed`
- current-decision: `branding-owned-outbox`
- current-decision: `catalog-api-cohost`
- current-decision: `catalog-transport-table`
- current-decision: `exact-route-audiences`
- current-decision: `independent-logical-module`
- current-decision: `no-ordinary-api-http`
- current-decision: `openapi-from-catalog-host`
- current-decision: `positive-event-revision`
- current-decision: `production-platform-undecided`
- current-decision: `public-cache-60-300`
- current-decision: `put-etag-omitted-after-normalization`
- current-decision: `recovery-gates-document-generation`
- current-decision: `reseed-only-recovery-lane`
- current-decision: `rfc9110-strong-if-match`
- current-decision: `shared-process-blast-radius`
- current-decision: `transport-ack-boundary`
<!-- doc-fact:branding-architecture:end -->

## Responsibility map

### `SharedKernel.Branding`

`SharedKernel.Branding` owns only host-agnostic, pure branding validation and normalization:

- safe brand-name normalization and validation;
- safe palette values, starting with narrow color formats such as `#RRGGBB`;
- typography allow-list validation for approved font-family values; and
- optional safe logo URI normalization and validation.

It does not own ViajantesTurismo HTTP DTOs or clients, integration events, route segments or API
prefixes, store interfaces, defaults, database schemas, application policy, cache policy, or UI
workflow decisions. Existing app-specific types in `SharedKernel.Branding` are migration source, not
the target ownership boundary.

### ViajantesTurismo Branding module

ViajantesTurismo owns the complete application-specific module:

- Branding HTTP and integration-event contracts, typed HTTP clients, and route segments;
- application behavior and full-state revision policy;
- persistence, `BrandingDbContext` schema/migrations, and ViajantesTurismo fallback default values;
- server-side validation integration using `SharedKernel.Branding` rules;
- the ASP.NET endpoint/authorization module mounted by a host; and
- host-local cache invalidation for public branding reads.

`BrandingDbContext` and the `branding` schema remain separate so schema, migration, history, and
outbox ownership stay clear. Branding tables remain in the Catalog physical PostgreSQL database;
co-location does not permit shared Catalog tables or a shared Catalog outbox.

### Catalog relationship

`ViajantesTurismo.Catalog.Api` is the process host. Catalog does not own Branding
fields, validation rules, workflows, contracts, permissions, tables, or public-rendering behavior.
The Catalog host composes the Branding ASP.NET module and its separate DbContext; the Catalog domain
does not reference Branding. This is logical separation only: both modules share one process, failure
domain, memory space, and the blast radius of every credential available to that process.

## Runtime

- Public.Web and Management.Web call the Branding HTTP contract on
  `ViajantesTurismo.Catalog.Api` through Catalog service discovery. There is no separate
  Branding executable.
- Admin document generation, regeneration, and payment instructions read only an Admin-owned local
  projection populated by `Admin.IntegrationEventWorker`. Admin has no Catalog/Branding HTTP or
  database credential, and fails closed (`503`, audit reason `BrandingUnavailable`) while the
  projection is missing or `Recovering`.

Ordinary production API-to-API HTTP is not a Branding state-distribution mechanism. A future gRPC
seam requires demonstrated synchronous need and a separate decision.

## State and delivery

Branding stores the current document with a source epoch and monotonically increasing positive
revision. Each write appends an immutable full-state revision and enqueues
`BrandingSettingsChangedIntegrationEvent`, carrying that epoch, positive revision, and full immutable snapshot, in
the same Branding transaction.

Implemented so far: the settings row carries `SourceEpoch` and `SourceRevision` (an optimistic
concurrency token), each change appends a row to `branding."BrandingSettingsRevisions"` and enqueues
the event in the same `SaveChanges`, and an unchanged save writes nothing. A writer holding a stale
revision gets `409 Conflict` from Management `PUT`. MigrationService runs the one-time bootstrap after
Branding migrations when it owns schema changes, and the governed executor runs it as a data step
otherwise: an existing valid row becomes revision 1, a missing row becomes the defaults at
revision 1, and invalid persisted settings stop initialization.

`Admin.IntegrationEventWorker` applies each event to `branding_projection.settings` and records it in
`branding_projection.inbox_messages` in one Admin transaction. Redelivered events are no-ops, older
revisions are acknowledged without change, and a newer revision closes any gap. An unexpected epoch, a
same-revision payload conflict, or an invalid envelope is recorded as `Rejected` with a sanitized reason
code and acknowledged, so it never blocks later revisions; infrastructure failures are retried by the
transport.

Branding owns `branding.outbox_messages`. Its relay atomically inserts the `ConsumerName = 'admin'`
envelope into the Catalog database's default `messaging.transport_messages` table and marks the
outbox row published. A crash before commit leaves neither change; a crash after commit leaves both.
SharedKernel EF messaging supplies context-qualified registration/mapping mechanics rather than one
universal outbox table.

`Admin.IntegrationEventWorker` claims and updates transport lease/retry/poison/`ProcessedAt` state in the
Catalog database, then applies through an Admin inbox to the local projection. Admin inbox,
projection, and epoch/revision watermark commit atomically. A crash after that Admin commit but before
transport acknowledgement redelivers after lease expiry; inbox identity and watermark comparison make
recovery idempotent. Admin and Catalog consumers stop after 10 failed attempts
(`IntegrationEventConsumerLimits.MaxConsumeAttempts`) and move the row to poison, and operators release poisoned rows
with `IntegrationEventTransportPoison`. The recovery fence does not count as a failure: the Admin Branding consumer
defers a fenced event without using an attempt (`IntegrationEventOutboxRelayOptions.DeferConsumeWhen`, log event 2103
`MessageHandlingDeferred`), so it stays pending until the authorized reseed. Each deferral waits twice as long as the
one before, from one second up to five minutes, so an authorized reseed can take up to five minutes to be delivered.

Projection reseed sets Admin state to `Recovering`, gates document generation, and pauses ordinary
relay polling and claims. A persisted recovery authorization permits only its exact reseed outbox and
`admin` transport event through a one-shot publish/claim/delivery lane; every ordinary row remains
fenced. The Admin transaction atomically applies that full snapshot with inbox, projection, watermark,
old/new audit, and return to `Ready`; failure leaves the authorized row retryable in `Recovering`.
A source restore that rewinds revision rotates the source epoch through a privileged audited operation;
ordinary delivery cannot change epochs. Source rewind stops Management writes and the relay before reseed. The
SharedKernel outbox has no supersession state, so restored old-epoch outbox rows are not marked at the source;
Admin quarantines old-epoch events on arrival instead (inbox `Rejected`, reason `superseded-epoch`), using the
epochs retired by audited transitions. Lost
projection/inbox/watermark recovery republishes the current full snapshot with a new event identity.
Writes, relay, claims, and document generation resume only after atomic return to `Ready`.

This is event-carried state transfer. Branding current state remains authoritative; append-only
full-state revisions are not an event-sourced aggregate, and the Admin projection needs no projection
framework.

## Authorization boundary

Catalog.Api uses `CatalogBearer` for exact `catalog-api` audience routes and `BrandingBearer`
for exact `branding-api` audience routes. Public Branding reads remain explicitly anonymous;
Management routes preserve `branding.read` and `branding.write`. No route accepts both audiences, and
no scheme authenticates by default: Catalog default/fallback policies select `CatalogBearer`, while
Branding policies select `BrandingBearer`. Management.Web exchanges tokens for the exact `branding-api`
audience.
The mounted module retains its configured CORS allow-list, public/mutation rate limits, management
`no-store` behavior, validation, and authenticated fallback policy. Local Keycloak remains local/CI
infrastructure; the production identity provider and concrete roles are undecided.

## Logo

The logo is uploaded, never typed. Management.Web shows an image input (PNG, JPEG or WebP, still images only, up to 1 MiB) and a
remove action; it has no logo address field.

- `PUT /api/v1/branding/settings/logo` (`BrandingWrite`, `If-Match` required, 428 without it) takes the raw image
  with its content type. The intake checks the declared type against the file signature, refuses SVG and every
  other type, refuses animated WebP and APNG (400 on `Content`, nothing stored; the check walks the container chunks
  after the malware scan and before the decode), scans for malware (a hit is 400, an unavailable scanner is 503), decodes within 2048 x 2048 pixels and
  4,000,000 pixels, and re-encodes to WebP of at most 40 KiB. Metadata is stripped by the re-encode.
- The result is stored once by lowercase SHA-256 in `branding."BrandingLogos"` and never updated. PostgreSQL checks
  that each blob contains 1 to 40,960 bytes. Concurrent uploads of the same image reuse the row through
  `INSERT ON CONFLICT DO NOTHING`. The logo row, new revision, and outbox entry commit in one transaction.
- Settings and revisions keep the hash. The Catalog host reclaims logos older than one day that have no current
  or historical revision reference, in batches of 128. The sweep skips locked rows. A writer locks the logo
  through commit so collection cannot remove a blob while it is being referenced.
- `DELETE /api/v1/branding/settings/logo` (`BrandingWrite`, `If-Match` required) removes the logo as a new revision;
  Management.Web uses it so unsaved edits to other fields are kept after an upload or a removal.
- `LogoUri` is always `null` or `/api/v1/public/branding/logo/{sha256}`. `PUT settings` accepts only `null` (remove)
  or the URL of the currently stored logo (keep); any other value is 400 on `LogoUri`.
- `GET /api/v1/public/branding/logo/{sha256}` is anonymous and rate limited. It answers `200` with
  `Cache-Control: public, max-age=31536000, immutable`, a strong `ETag` equal to the hash,
  `X-Content-Type-Options: nosniff` and `image/webp`. `If-None-Match` gives `304`. Malformed or missing addresses
  and rows with inconsistent hash or media type return `404`.
- Catalog caches successful anonymous logo responses for one minute in its bounded output cache. The cache varies by
  the exact content address and CORS origin. Logos are immutable, so there is no settings tag to evict. On a cache
  miss, the store checks the media type and recomputes SHA-256 before constructing the logo.
- `BrandingSettingsChangedIntegrationEvent` gains the optional `LogoSha256`, `LogoContentType` and `LogoContent`
  (bytes). Version stays 1: absent fields mean no logo, and null fields are omitted from the JSON. Reseed and epoch
  rotation republish them.
- The Admin projection validates before applying: all three fields or none, hash equals the SHA-256 of the bytes, at
  most 40 KiB, `image/webp`. A violation is rejected with reason `invalid-logo` and acknowledged.
- Document snapshots embed the projected bytes as a `data:image/webp;base64,...` URI and record the logo hash in the
  branding version; see [Generated travel documents](generated-travel-documents.md).

### Event size and recovery

Each revision that has a logo carries its full WebP bytes. The Admin consumer can apply any newer revision when
previous revisions arrive later or are missing. A delta referring to logo bytes from a skipped revision could
neither render that logo nor close the gap. Reseeds and epoch rotations use the same self-contained payload.
The maximum logo adds 54,616 base64 characters. The measured snapshot with a maximum-size unchanged logo
and a 120-character escaped brand name was 55,909 UTF-8 bytes, within the 65,536-byte JSON payload budget.

The producer and Admin worker check UTF-8 payload size before enqueue and deserialization, respectively.
PostgreSQL enforces the budget on `branding.outbox_messages` and on the Admin Branding messages in the Catalog
database's `messaging.transport_messages` broker. The Admin inbox records identity, epoch, revision, and
outcome only. Its projection checks the decoded logo against the 40 KiB budget and its content address.

A deterministic 1024 × 512 noisy JPEG measured 364,843 bytes. Its first WebP candidate at 512 pixels and
quality 90 measured 80,028 bytes. The 384 × 192 variant at quality 60 fit at 20,946 bytes. The 40 KiB cap
and variant ladder are unchanged.

Apply the Catalog and Branding migrations before deploying the process that collects orphans. Apply the
Branding migration while the old Catalog writers are stopped or drained so the collectors and writers use
the same row-lock protocol. Before migrating an existing database, count out-of-bound logo and payload rows.
If any exist, stop the migration and review those rows through the recovery process before correction.
Current and historic revisions retain their logos. A cumulative retained-history limit requires a separate
revision retention decision.

```sql
SELECT count(*) FROM branding."BrandingLogos"
WHERE octet_length("Content") NOT BETWEEN 1 AND 40960;

SELECT count(*) FROM branding.outbox_messages
WHERE octet_length("Payload") > 65536;

SELECT count(*) FROM messaging.transport_messages
WHERE "ConsumerName" = 'admin'
  AND "EventType" = 'branding.settings.changed'
  AND octet_length("Payload") > 65536;
```

## Styling safety

The migration must not introduce arbitrary user-editable CSS. Editors choose safe branding values;
the server stores normalized values; renderers project those values into fixed CSS variable names.

## Editable values and validation rules

Editable Branding settings are intentionally narrow:

| Value | Editable? | Validation owner | Rules |
| --- | --- | --- | --- |
| Brand name | Yes | `SharedKernel.Branding` | Normalize and trim; require non-empty public display text within the contract maximum. |
| Palette | Yes | `SharedKernel.Branding` | Accept only safe color tokens such as `#RRGGBB`; reject named colors, functions, variables, comments, and CSS fragments. |
| Typography | Yes | `SharedKernel.Branding` | Accept only exact values from the approved font-family allow-list after normalization. |
| Logo | Optional | Branding module | Upload only (still PNG, JPEG, WebP; animated images are rejected); see [Logo](#logo). `LogoUri` is `null` or the stored logo URL. |
| Icons | Deferred | Future brand-assets epic | Favicons, touch icons, app icons, social-preview images, and icon sets require asset metadata, dimensions, media-type checks, and public head-tag rendering before becoming editable. |

Reject values that look like CSS or script payloads, including semicolons, braces, selectors, `url()`,
`var()`, `calc()`, comments, `<script>`, `javascript:`, `data:`, and raw style attributes.

## Management workflow

Current workflow:

1. Management.Web loads Branding settings through the Branding typed client hosted by Catalog.
2. An editor changes brand name, palette, or typography, uploads a logo image, or removes the logo.
3. Management.Web submits the full Branding settings payload, or the raw image to `PUT settings/logo`, to the Branding routes.
4. The server validates all values with `SharedKernel.Branding` rules.
5. Valid settings are saved by the ViajantesTurismo Branding module.
6. Invalid settings return a validation problem; callers show safe field-level messages.

The route keeps full-state replacement and enforces optimistic concurrency.
Management `GET` returns `SourceEpoch`, `SourceRevision`, and strong opaque
`ETag: "<epoch>:<positive-revision>"`. `PUT` requires `If-Match`; absence returns 428. RFC 9110
strong comparison applies: any strongly matching member of a valid entity-tag list succeeds, while a
valid nonmatching list or weak tag returns 412. `If-Match: *` succeeds for the existing singleton and
would return 412 if it did not exist. Only malformed field syntax, including an invalid mixture of
the alternative `*` and list forms, returns 400.

A false precondition writes no current/history/outbox state and is not retried automatically. The
editor reloads and deliberately reapplies or merges changes. A successful normalized `PUT` returns the
epoch and new revision but no `ETag`; the client follows with `GET` to obtain the next opaque validator.
The `GET` atomically replaces the editor's document, epoch, revision, and validator, so an intervening
writer is observed rather than paired with stale local content. Branding OpenAPI advertises `ETag` on
Management `GET`, not successful `PUT`, and describes the
conditional request outcomes. Tests cover normalization plus validator refresh, two editors,
an intervening write between `PUT` and `GET`, matching/nonmatching lists, wildcard, weak tags, missing
headers, and malformed syntax.

Management.Web treats Branding as operational configuration. It should keep the edit UI functional:
clear forms, validation messages, simple swatches, and previews of the saved values. It should not
inherit the richer public marketing presentation as its own UI style.

Preview, review, scheduled publish, and multi-step approval are deferred until implemented. Do not
document them as current behavior or add UI/API assumptions for them before their feature slices exist.

Icon and brand-asset management is also deferred. Branding includes icons conceptually, but this slice
only stores a single optional logo. A follow-up epic should model favicons, application/touch icons,
social preview images, asset dimensions, media types, upload/select workflows, and public `<head>`
rendering separately.

## Public rendering contract

Public rendering uses a public-safe DTO only:

- brand name for display text;
- optional logo URL (the generated public route) for image rendering;
- palette values already normalized into safe tokens;
- typography values from the allow-list;
- no internal identifiers, audit metadata, drafts, validation errors, editor names, or PII.

Public.Web renders Branding settings in an SSR-friendly way by assigning values to a fixed set of CSS
custom properties: the `--site-*` design tokens of `PandaBear.SharedKernel.Blazor.Site`, overridden in the
`/theme.css` stylesheet with `light-dark()` so the brand colours are the light scheme and a lightened mix of
them the dark one. The variable names are code-owned; only the variable values come from validated Branding
settings. The stylesheet is a separate response because the content security policy allows only
`style-src 'self'`.

Public.Web owns the customer-facing presentation layer on top of those shared tokens. It can use the
same brand name, logo, palette, and typography to produce polished marketing layout, soft surfaces,
cards, navigation, and responsive spacing without adding public-only styling fields to
`SharedKernel.Branding`.

Public renderers must not emit user-provided CSS blocks, selectors, style attributes, `<style>`
payloads, scripts, or arbitrary URL-bearing CSS.

## OpenAPI ownership through co-hosting

`dotnet ci openapi refresh --target branding` regenerates the Branding
artifacts. The `branding` target in `.config/sharedkernel-ci.json` builds Catalog.Api's
Branding-only document generation mode. Canonical `branding` and `public-branding` artifacts remain
under `ViajantesTurismo.Branding.Contracts.Http/OpenApi` and remain owned by Branding contracts;
co-hosting does not merge them into Catalog contract ownership. Catalog's own `v1` document includes the
co-hosted Branding routes.

Generation from the Catalog host retains the trusted no-network/fail-closed metadata rules, and the
Branding drift guards prove the Branding artifacts contain only the intended Branding routes.

## Related documentation

- [ADR-040: Branding Module Co-hosting and State Distribution](adr/20260724-branding-module-co-hosting-and-state-distribution.md)
- [Catalog bounded context](bounded-contexts/Catalog.md)
- [API client boundaries](API_CLIENT_BOUNDARIES.md)
- [Caching strategy](caching-strategy.md)
- [Production readiness](operations/production-readiness.md)
- [Generated endpoint route map](architecture/generated-endpoint-route-map.md)
