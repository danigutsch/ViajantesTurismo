# Generated travel documents

This plan defines the generated travel document scope.

Owner: Admin application maintainers. Manually maintained specification, reviewed October 20, 2026.
[ADR-036](adr/20260710-generated-travel-document-format-and-workflow.md) owns the intermediate-format
choice; this page owns use cases, boundaries, delivery requirements, and first-slice status.

## Navigation

- [Use cases](#use-cases)
- [Source-data boundaries](#source-data-boundaries)
- [Editable intermediate format](#editable-intermediate-format)
- [PDF generation requirements](#pdf-generation-requirements)
- [Manual review and finalization workflow](#manual-review-and-finalization-workflow)
- [Template registry](#template-registry)
- [Legal contract text](#legal-contract-text)
- [Document authority](#document-authority)
- [First vertical slice](#first-vertical-slice)
- [Current evidence and remaining gates](#current-evidence-and-remaining-gates)

## Current evidence and remaining gates

The first-slice plan and format decision are complete planning artifacts. They do not mean every
production workflow or PDF accessibility requirement is implemented. Verify current behavior from
these source/test owners before widening the slice:

| Boundary | Current evidence | Remaining delivery gate |
| --- | --- | --- |
| Draft creation, source/template identity, approved editable fields | `Admin.Application/Documents/ContractDocumentDraftFactory.cs`; `Admin.UnitTests/Documents/DocumentDraftTests.cs` | Template versions live in the in-code registry (`Admin.Domain/Documents/DocumentTemplates.cs`); a governed, persisted template store and full source freshness enforcement remain separate work |
| Draft idempotency, review/finalization commands, lineage | `Admin.Application/Documents/`; `Admin.UnitTests/Application/Documents/`; `Admin.UnitTests/Documents/DocumentLineageLifecycleTests.cs` | Do not close review/retention hardening from this plan alone; verify reviewer identity, reasons, stale-source behavior, and denied transitions against current tests |
| Legal contract text | `Admin.Domain/Documents/DocumentLegalTexts.cs`; `Admin.UnitTests/Documents/ContractTemplateLegalTextTests.cs` | Counsel-approved Portuguese text, the final clause list and jurisdiction confirmation are external; see [Legal contract text](#legal-contract-text) |
| Rendering | `Admin.Application/Documents/DocumentArtifactRenderer.cs` maps to semantic HTML | PDF renderer selection, tagged PDF output, and assistive-technology verification are pending; HTML structure does not prove PDF conformance |
| Branding snapshot | `Admin.Application/Documents/DocumentBrandingSnapshotFactory.cs` currently captures values via `IBrandingApiClient` and hashes them | ADR-040's Admin-local revisioned projection and recovery fence are planned, not implemented by this document |
| Delivery | Admin document endpoints, contract-owned client, Management download proxy | Governed object storage and legal hold are separate work; see the retention policy |

Paths in this table are relative to `src/ViajantesTurismo.` or `tests/ViajantesTurismo.` as
appropriate. Keep business document rendering separate from repository documentation generation:
regenerating a Markdown diagram never approves or finalizes a customer artifact.

## Goal

Generate travel documents from existing booking, customer, tour, pricing, payment, and operational
source data, allow staff to review and finalize the content, and produce accessible PDFs for
customers and internal operations.

The first implementation must stay small: one document type, one vertical slice, no new rendering
framework until tests prove the required behavior.

## Draft command retries

Draft generation and regeneration require an `Idempotency-Key` header. A caller creates an opaque
token for one intended operation and reuses it when retrying that operation. Missing or malformed
keys return a validation problem before document queries, writes, or audit persistence. Other
document lifecycle routes retain their existing contracts.

The server selects the template and calculates a fingerprint from the template identifier and
version. HTTP callers never supply a fingerprint. Keys are scoped to the operation and booking or
source document, preserving existing persisted operation identities. Reusing a key with the same
inputs replays the completed document identifier; reusing it with different inputs returns a
conflict. Different keys represent distinct intended operations, even when their inputs match.

Earlier alpha versions stored only the resulting document identifier for completed keys. Those
entries cannot verify the original template inputs and now return a conflict, even when a caller
retries with the same template. Existing documents and key records remain intact. Staff must inspect
the existing document before deciding whether a new operation is needed; clients must not automatically
retry these conflicts with a new key, which could create an unintended additional draft.

Application command composition performs replay checks before mutable booking and document
validation. Preparation validates source data before acquiring a durable processing claim; mutation
starts only after ownership is acquired. Completion, the document change, and its successful audit
events commit in the same unit of work. A failure must not leave a completed key without its document.
Endpoint code remains responsible for HTTP binding, authorization, and response mapping.

Application commands, the coordinator, and typed client methods require an explicit operation key.
The client does not silently generate one. The staff UI creates the key for the intended operation,
retains it after an unsuccessful attempt, and starts a new operation after success or a resource change.

## Use cases

The epic covers several generated travel document categories. The first implementation should prove
one path without blocking later document types.

| Document type | Audience | First-slice status | Notes |
| --- | --- | --- | --- |
| Customer-facing tour service contract draft | Customer | In first slice | Smallest customer-visible path that exercises structured draft, review, HTML rendering, storage, retention, branding snapshot, and regeneration. |
| Travel summary | Customer | Later slice | Can reuse the confirmation workflow once itinerary and localization needs are proven. |
| Itinerary | Customer or staff | Later slice | Needs richer day-by-day tour content and localization review before PDF rendering. |
| Partner briefing | Partner | Implemented | Booking operations data for a service partner, without customer personal data. See [Partner and tour-presentation documents](#partner-and-tour-presentation-documents). |
| Tour presentation | Prospective client | Implemented | Belongs to a tour, not a booking: itinerary, inclusions, pricing and a call to action. |
| Voucher | Customer or supplier | Later slice | Needs supplier-facing privacy rules and redemption/audit policy. |
| Approved legal contract template | Customer and staff | Placeholder only | The contract carries versioned, non-editable placeholder clauses. Production use needs counsel-approved Portuguese text and stronger retention rules. See [Legal contract text](#legal-contract-text). |
| Proposal | Customer | Later slice | Needs expiration, pricing validity, and conversion-to-booking rules. |
| Invoice or receipt | Customer and finance staff | Later slice | Needs accounting ownership, payment/tax policy, and retention confirmation. |
| Internal operations packet | Staff | Later slice | Needs staff-only audience rules and stricter operational-data authorization. |

### Customer-facing tour service contract draft

Purpose: prepare a reviewed customer-facing tour service contract draft after the booking is confirmed or
completed.

Expected content:

- booking reference and tour identity
- customer and companion names when required by the document
- tour dates, itinerary summary, meeting point, and included services
- payment summary that avoids exposing sensitive payment details
- operational notes that are approved for customer visibility
- cancellation, change, and support contact instructions

### Internal operations packet

Purpose: give staff a printable or downloadable trip-support packet for manual operations.

Expected content:

- booking reference, tour identity, and customer/companion roster
- logistics notes needed by staff
- non-sensitive payment state summary
- manual-review notes and completion state

Internal packets may include more personal data than customer-facing packets, but only when the
staff role is authorized and the purpose is operationally necessary.

### Regenerated corrected packet

Purpose: regenerate a draft after source data changes or after a template update.

Expected behavior:

- existing finalized PDFs remain immutable audit records
- regeneration creates a new draft or revision
- previous manual edits are carried forward only when the field still matches the new template and
  remains safe for the document audience
- staff must review before the corrected packet is finalized

## Source-data boundaries

Generated documents read from existing authoritative records. They must not become the source of
truth for bookings, customers, tours, pricing, payments, or operational data.

| Source data | Boundary | Rule |
| --- | --- | --- |
| Booking data | Admin booking model | Read booking identity, status, selected tour, customer link, companion link, price snapshot, and classified note fields approved for the selected document audience. Do not update booking fields through document editing. |
| Customer data | Admin customer model | Read only fields required by the selected document audience. Do not copy unnecessary personal data into drafts. |
| Tour data | Admin/Catalog-owned tour data exposed through existing contracts | Read public itinerary and operational fields through the owning boundary. Do not query another context's database directly. |
| Pricing and payment state | Admin pricing/payment model | Use booking price snapshots and coarse payment state. Do not include payment secrets, card data, or processor payloads. |
| Discount data | Admin pricing/discount model | Read discount labels or totals only when required for customer-facing explanation or finance traceability. Do not expose internal approval notes or rules. |
| Localization data | Localization resources or content owner | Render in the requested supported language. A language the template is not written in is a validation result; no other language is substituted. Track language and template version; do not auto-publish machine-translated legal or customer text without human review. |
| Branding data | Admin-owned local Branding projection under ADR-040 | Capture the projected values and their positive source revision for each draft. Generation and regeneration require a usable projection. Retain the captured values for existing artifacts. |
| Staff-entered document edits | Document draft | Store only approved document-specific text. Do not write edits back to booking, customer, tour, or payment records. |
| Template metadata | In-code template registry entry | Record template identifier and version used for draft and PDF generation. See [Template registry](#template-registry). |

Document generation should record source identifiers and version signals, not duplicate whole source
records unless a finalized document needs an immutable customer-facing copy of specific text.

### Required source fields

Decision (owner default, recorded for the required-source issue): the tour service contract requires
the booking, its tour and its primary customer, plus the companion when the booking names one. Pricing
and payment state are bound into the draft but never block generation. Generation and regeneration
read the same sources through the same factory. Each row below blocks generation: nothing is claimed,
saved or rendered, and the rejection is audited with metadata only. No row only warns.

| Source | Field or record | Required when | Missing or invalid result | Audit reason | Owning record |
| --- | --- | --- | --- | --- | --- |
| Booking | Booking record | Always | `404` booking not found | `BookingNotFound` | Booking |
| Booking | Status `Confirmed` or `Completed` | Always | `409` booking not accepted | `StateConflict` | Booking |
| Primary customer | Customer record | Always | `404` customer not found | `StateConflict` | Customer |
| Primary customer | `primary-traveler-name`, non-blank, at most 257 characters | Always | `400`, field `primary-traveler-name` | `ValidationRejected` | Customer |
| Primary customer | `primary-traveler-bike-type`, a known bike type | Always | `400`, field `primary-traveler-bike-type` | `ValidationRejected` | Booking |
| Companion | Customer record | The booking names a companion | `404` customer not found | `StateConflict` | Customer |
| Companion | `companion-traveler-1-name`, non-blank, at most 257 characters | The booking names a companion | `400`, field `companion-traveler-1-name` | `ValidationRejected` | Customer |
| Companion | `companion-traveler-1-bike-type`, a known bike type | The booking names a companion | `400`, field `companion-traveler-1-bike-type` | `ValidationRejected` | Booking |
| Tour | Tour record and its aggregate | Always | `404` tour or booking not found | `TourNotFound` or `BookingNotFound` | Tour |
| Tour | `tour-name`, non-blank, at most 128 characters | Always | `400`, field `tour-name` | `ValidationRejected` | Tour |
| Tour | `included-services` fit the finalized artifact limit after HTML escaping | Always | `400`, field `artifact` | `ValidationRejected` | Tour |
| Locale | Omitted, or a locale the template is written in | Always | `400`, field `locale` | `ValidationRejected` | Request |
| Branding | A usable Branding projection | Always | `503` branding unavailable | `BrandingUnavailable` | Branding projection |
| Pricing | `total-price` and currency | Never blocks | Bound as today; no check | None | Booking |
| Payment | `payment-status` | Never blocks | Bound as today; no check | None | Booking |

Validation result shape: a `400` validation problem whose `errors` object has one key, the stable
field identifier (for example `companion-traveler-1-name`), and a message naming that field and the
rule. Missing records use the `404` or `409` problem shown above. No result echoes the rejected value,
a name or any other personal data. The rejection audit stores only the operation, reason code,
booking identifier and correlation. Staff correct the owning source record and generate again;
document edits never write back to source records.

`ContractDraftRequiredSourceTests`, `ContractDocumentDraftFactoryTests` and
`GenerateContractDraftCommandHandlerTests` in `Admin.UnitTests/Application/Documents/` cover the
eligible, ineligible and missing-source paths of each field group.

## Editable intermediate format

ADR-036 chooses a structured, versioned, editable document draft as the intermediate format. The PDF
is a generated output, not the editing surface or canonical document state.

The intermediate draft should contain:

- document type and audience
- template identifier and template version
- source record references and source version/hash signals
- ordered sections with stable field identifiers
- generated field values
- staff overrides for fields that are explicitly editable
- review state, reviewer identity, timestamps, and finalization state

Do not store the draft as arbitrary HTML, Markdown, DOCX, or a binary PDF. Rich text can be added
later only for fields that have a proven business need and a sanitizer/accessibility test plan.

## PDF generation requirements

Status: requirements for a future renderer; no PDF library is selected or installed.
Before selecting one, render a synthetic contract with headings, a table, links, accents, long text,
and page breaks. Verify tagging, logical reading order, language, keyboard/link behavior, font/text
extraction, and screen-reader output. A visual snapshot alone cannot prove accessibility. Record
renderer/version/options and remove uncontrolled timestamps or identifiers from reproducibility
checks; retain required business timestamps from the immutable draft.

Reject image-only output and unsupported accessibility claims. Keep HTML as the current derived
artifact until the PDF boundary has automated structural checks plus manual assistive-technology
review. Choosing a renderer requires its own dependency/license/supply-chain review.

PDF generation is a derived rendering step from a reviewed draft.

Minimum requirements:

- deterministic output for the same finalized draft, template version, and renderer version
- stable file name and metadata policy that avoids personal data in paths or object names
- selectable text instead of image-only pages
- embedded or declared document language
- document title built from document type and an opaque reference only, with no personal data
- semantic heading structure and reading order
- tagged tables or list structure where tables/lists are rendered
- link text that is meaningful outside visual context
- sufficient color contrast and no color-only status indicators
- page numbers and repeated headers/footers that do not confuse screen-reader order
- PDF metadata that records document type, template version, and generated timestamp without PII
- automated tests for generated HTML or renderer input, plus at least one snapshot or approval test
  for the PDF-generation boundary when a renderer is selected

The first slice currently emits a deterministic, semantic HTML artifact payload with an opaque `.html`
object name. The renderer is isolated from draft state so a PDF renderer can replace this payload without
changing review, finalization, retention, or revision behavior. No PDF library is bundled; selecting a renderer is a separate decision that must test its
accessibility boundary. Add templates only after the first path proves storage, audit, review, and
regeneration behavior.

## Manual review and finalization workflow

Documents move through explicit states:

1. `DraftGenerated`: source data and template produced an editable draft.
2. `InReview`: staff opened the draft for review.
3. `ChangesRequested`: staff identified source data or document edits that must be corrected.
4. `Approved`: staff confirmed the content is ready to render.
5. `Finalized`: an artifact was generated and sealed for distribution or operations.
6. `Superseded`: a newer finalized revision replaces this one for future use.
7. `Voided`: staff invalidated the finalized artifact because it must not be used.

Rules:

- Only authorized staff can generate, edit, approve, finalize, download, void, or regenerate.
- Placing, releasing and listing disposition holds needs the separate `document.hold` permission, granted to the `Admin` role only by
  default (a pending Product decision); see [document retention and legal hold](operations/document-retention-and-legal-hold.md).
- The first vertical slice is Admin-only with global staff scope; it does not introduce a per-booking
  assignment model.
- The same authorized Admin can generate, review, approve, and finalize a revision. Each action has
  its own audit record with the actor and timestamp.
- Customer-facing contract drafts can be generated or regenerated only for `Confirmed` or `Completed`
  bookings; `Pending` and `Cancelled` bookings are ineligible.
- Authorization must evaluate the actor role, document audience, operation, and booking/document scope;
  [Document authority](#document-authority) records how the current routes do this.
- Review shows the captured source version and template version. For in-review and approved
  contract revisions, the details projection includes `reviewFreshnessWarnings` when it finds
  a problem with the current source or template. The Management Web page displays the warnings
  before staff submit a decision. The flags report source changed, template changed, or source unavailable without
  exposing the current source version or field values. Approval and finalization verify freshness
  again on submission.
- Staff edits must be limited to fields declared editable for the document type.
- High-risk source data changes require updating the source record first, then regenerating.
- A regenerated revision whose source or template version changed cannot be approved until a reviewer
  acknowledges the changes (see [Regeneration](#regeneration)).
- Finalization must be explicit; opening or saving a draft cannot finalize an artifact.
- Finalized artifacts are immutable. Corrections create a new revision.
- Download and view events are audited without logging document content.

## Template registry

Decision (owner default, recorded for the versioned template issue): templates stay in code. Each
`DocumentTemplate` entry in `DocumentTemplates.Registry` records an identifier, a positive integer
version, the document type, the audience, the one locale it is written in, the rendered title and
section heading, the ordered field identifiers, and an approval state (`Draft`, `Approved` or
`Retired`). The registry rejects two entries with the same identifier and version.

| Template | Version | Type | Audience | Locale | State |
| --- | --- | --- | --- | --- | --- |
| `tour-service-contract` | `1` | `BookingConfirmationContract` | `Customer` | `en` | `Approved` |
| `tour-partner-briefing` | `1` | `PartnerBriefing` | `Partner` | `en` | `Approved` |
| `tour-presentation` | `1` | `TourPresentation` | `Prospect` | `en` | `Approved` |

Rules:

- Version selection: new drafts use the highest approved version of the template, compared as a
  number. `Draft` and `Retired` versions never generate drafts. A template without an approved version
  returns `409 Conflict`, audited as `StateConflict`, and creates nothing. Generation and regeneration
  reject a requested version that is not the current approved one.
- Field order: the factory places generated fields in the template's declared order and skips declared
  fields that are absent, such as the companion field set for a booking without a companion. A field
  the template does not declare is rejected.
- Locale: an omitted locale uses the entry's locale. A requested locale must name that locale; any
  other well-formed locale returns a `400` validation result on `locale` with no fallback.
- Immutability: a draft records the template identifier and version it was generated from. Approval and
  finalization require that version to be current, so a retired version needs regeneration. A
  finalized revision keeps its version and artifact when a later version is approved; regeneration
  creates a new revision flagged `TemplateChanged`.
- Rendering uses the locale, title and section heading of the draft's own registry entry.

To change a template, add the next version as `Approved` and set the previous version to `Retired` in
the same change. `DocumentTemplateRegistryTests`, `DocumentTemplateVersionImmutabilityTests` and
`ContractDraftTemplateSelectionTests` cover version selection, approval state, field order, locale
and finalized immutability.

## Legal contract text

Decision (owner default, pending owner and counsel review): legal text stays in code next to the
template registry. Each contract template version carries one `DocumentLegalText` entry from
`DocumentLegalTexts`, which records:

- the jurisdiction as an ISO 3166-1 alpha-2 code
- the one locale the text is written in, which must be the template's locale
- a legal-text version identifier
- an approval state
- the required clauses, in rendering order

The only registered text is an English placeholder for Brazil. Portuguese (`pt-BR`) legal text is
pending counsel, so no contract template is written in Portuguese yet.

| Template | Version | Jurisdiction | Locale | Legal-text version | State | Clauses |
| --- | --- | --- | --- | --- | --- | --- |
| `tour-service-contract` | `1` | `BR` | `en` | `BR-en-placeholder-1` | `PlaceholderPendingCounselReview` | 6 |

Rules:

- Approval states: `NotApproved` text cannot generate contracts.
  `PlaceholderPendingCounselReview` text generates contracts whose every clause and evidence section
  read `Pending counsel review`. It is not approved for production customer use.
  `CounselApproved` text is the only state intended for production.
- Refusal: generation and regeneration of a contract whose template version carries no legal text,
  or text that is `NotApproved`, return a `400` validation result on `legalText` naming the
  jurisdiction and locale. They are audited as `ValidationRejected` and create nothing. A request
  for `pt-BR` still returns the `locale` validation result, with no fallback to English.
- Required clauses: the factory appends one field per clause after the template's declared fields.
  Each clause field (`legal-clause-<id>`) is `Public` and not editable. A staff edit returns
  `409 Conflict`, audited as `StateConflict`. A clause field identifier can never also be a declared
  template field.
- Rendering: the finalized artifact renders the clauses from the draft's own registered version,
  never from draft field values, in a `Legal terms` section. It then renders a
  `Legal text evidence` section with these entries:
    - the template identifier and version
    - the jurisdiction
    - the legal-text version
    - the review status
    - the clause identifiers
    - the clause set SHA-256 digest of the clause identifiers, headings and text, in order
- Evidence: the sealed artifact bytes, whose SHA-256 the draft already stores, carry that evidence,
  and the draft keeps its template identifier and version. No new column is needed.
- Immutability: a registered legal-text version never changes.
  `ContractTemplateLegalTextTests` pins the placeholder clause set digest
  `b73a91556c094073555dbc0d659ade2af37095ae4f5e2538818d00fceab9242d`. New or counsel-approved text is
  a new legal-text version on a new template version, with the previous version `Retired`. A
  finalized artifact keeps the legal-text version and clauses it was rendered with.
- The evidence labels are English. Translated labels arrive with the first non-English legal text.

Owner defaults, marked for review:

- Version `1` of `tour-service-contract` gained its legal text in place rather than through a
  version `2`. No production publication exists yet, so no stored draft or artifact used version `1`
  without legal text. After the first production publication, every legal-text change needs a new
  template version.
- The placeholder may generate contracts, so the single-Admin contract workflow keeps working
  before counsel delivers text. Production use waits for `CounselApproved` text.
- Brazil (`BR`) is the jurisdiction, and the six placeholder clauses cover these subjects:
    - booking and payment
    - cancellation and refunds
    - traveler responsibilities
    - liability
    - personal data
    - governing law

  Counsel confirms or replaces these subjects.

Still external (counsel):

- the approved Portuguese source text
- any English translation counsel approves
- the final clause list
- confirmation of the jurisdiction

`ContractTemplateLegalTextTests`, `DocumentLegalTextTests`, `ContractLegalTextGenerationTests` and
`ContractLegalTextArtifactTests` cover these rules.

## Partner and tour-presentation documents

Decision (owner default, recorded for the partner and tour-presentation issue): both document types
are generated by an Admin through `document.manage`, use the `en` registry entries above, and share
the structured draft model, review lifecycle, renderer, audit and retention of the contract.

| Document | Route | Source | Audience |
| --- | --- | --- | --- |
| Partner briefing | `POST /api/v1/documents/bookings/{bookingId}/partner-briefings` | One `Confirmed` or `Completed` booking and its tour | `Partner` |
| Tour presentation | `POST /api/v1/documents/tours/{tourId}/presentations` | One tour; no booking or customer data is read | `Prospect` |

Both routes take the `Idempotency-Key` header and the optional `locale` query value of contract
generation, return `201 Created` with the document, and reject an unavailable locale with no fallback.

Partner field allowlist: `booking-reference`, `tour-name`, `tour-dates`, `included-services`,
`traveler-count`, `regular-bike-count`, `e-bike-count` and the editable `partner-instructions`. Every
field is `Public` or `Operational`. Customer and companion names, contact details, booking notes,
prices and payment state are never bound, so a partner briefing carries no customer personal data.
The allowlist is the registered template's field order; the factory rejects any other field. The
briefing uses the booking and tour source version of the contract, so any source change, including a
name change, flags it for regeneration. Treat the free-text `partner-instructions` override as
operational text and keep personal data out of it.

Tour presentation content: `tour-reference`, `tour-name`, `tour-dates`, an editable `itinerary` that
defaults to the tour's dates and duration, `included-services`, the double-occupancy price, single
supplement and both bike rental prices in the tour currency, and an editable `call-to-action`. Every
field is `Public`. The source version hashes the tour's identity, dates, prices, currency and
inclusions. A missing tour returns `404` and is audited as `TourNotFound`. A retired tour is not
yet blocked; that rule belongs to a later slice.

Tour documents are not tied to a booking. `DocumentLineages`, `DocumentDrafts` and
`DocumentAuditRecords` gain a nullable `TourId`, and `BookingId` becomes nullable on lineages and
drafts. The `CK_DocumentLineages_BookingOrTour` and `CK_DocumentDrafts_BookingOrTour` checks require
exactly one of them. `UX_DocumentLineages_TourId_Type` allows one presentation lineage per tour. The
booking eligibility trigger skips rows without a booking. An audit record names the booking of a
booking document or the tour of a tour document, never both. The migration is
`20261128213641_AddTourScopedDocuments`. Its governed scripts are
`admin-tour-scoped-documents.sql` and `admin-tour-scoped-documents-verify.sql` under
`src/ViajantesTurismo.MigrationService/Expansions/PostgreSql/`. `MigrationTourScopedDocumentsPostgreSqlTests`
rehearses the governed expansion with scoped roles, its retry, a rejected unvalidated check and the EF
rollback. The rollback requires that no tour document exists and restores `BookingId` as `NOT NULL`
with no column default. `DocumentStorePostgreSqlTests` proves the trigger skips tour documents and that both checks
reject a row naming both or neither source.

Approval and finalization check a tour document against the current tour version, and a booking
document against the current booking version. Regeneration rebuilds a revision from the current
approved template of its own document type. The Management Web document page links back to the
booking or, for a tour document, to the tour. `AudienceDocumentDraftFactoryTests`,
`SingleAdminAudienceDocumentWorkflowTests` and `DocumentTourScopeTests` cover the allowlist, the
presentation content, the sole-Admin workflows and the tour scope.

## Document authority

Decision (owner default, recorded for the document authorization issue): every generated-document
route is Admin-only. Each route requires an authenticated staff identity and one permission. The
`Admin` role is the only built-in role that holds any of the three permissions below.

| Scope | Decision |
| --- | --- |
| Role | `Admin` only. `Operator` and `Reader` receive `403` on every document route; anonymous callers receive `401`. A rejection happens before any audit, write, or log of request content. |
| Purpose | `document.manage` covers generate, preview (`GET /api/v1/documents/{id}`), review, change requests, change acknowledgement, field edits, approval, finalization, regeneration, voiding and download. `document.hold` covers holds; `payment.manage` covers payment instructions. |
| Audience | Every document audience uses the same Admin-only permission. Customer, partner, prospect and staff documents have no separate audience permission until a non-Admin role needs document access. |
| Booking or document scope | Global. An Admin can act on any booking's or tour's documents; there is no per-booking assignment model. The same Admin can generate, review, approve and finalize one revision, and each step is audited separately. |
| Audit read | No audit-read endpoint is exposed. Operations reads the metadata-only audit records directly under the [retention policy](operations/document-retention-and-legal-hold.md). |

The audit store is append-only. `IDocumentAuditStore` adds and purges records but has no read path,
and the Admin read model does not map `DocumentAuditRecords`. A listing endpoint would need a new
read projection, paging and a PostgreSQL-backed query test. Without those, an endpoint could show
actor identifiers to a broader audience than the records need. A future audit-read route must
require `document.manage` and join the route inventory in `DocumentEndpointRouteCase`. The inventory
test fails for any document route without an expected policy.

The Management Web document pages and download proxy also require the `Admin` role. Logs, telemetry
and audit records carry only the operation, outcome, reason code, correlation and opaque
identifiers. `DocumentRouteAuthorityTests`, `DocumentPrivacySafeguardTests` and
`DocumentHoldEndpointTests` in `Admin.ApiServiceTests/Documents/` cover the denied roles, the
anonymous and unknown-role cases, the sole-Admin principal and the content-free logs.

## Storage, retention, audit, and regeneration

### Storage

Store document records separately from booking/customer/tour aggregates. A document record should
reference source records by opaque identifiers and store only the document-specific draft and
artifact metadata needed for review, finalization, retention, and audit.

PDF artifacts should use non-PII object names. Store display names separately and build them only for
authorized UI responses.

### Retention

The [document retention and legal-hold policy](operations/document-retention-and-legal-hold.md)
(`DOC-RET-1.0`) is accepted by Product. Unfinalized drafts become purge-eligible after 30 days and audit records
after 24 months. Active lineage holds restrain the scheduled draft, audit, and idempotency purges.
Authorized staff can place, review, and release holds in Management Web. Placement and release
write metadata-only audit evidence. Release follows the staff directory: a sole Admin releases alone,
and with two or more active staff members a different member approves. Finalized, superseded, and voided
artifacts are kept indefinitely, with no automatic expiry or deletion endpoint. Jurisdiction-specific
exceptions are `Pending legal review`. The policy's
[default decisions](operations/document-retention-and-legal-hold.md#default-decisions-for-owner-review)
await the owner's review. The policy makes no GDPR/LGPD compliance claim.

### Audit

Audit events should capture:

- operation name
- opaque or pseudonymous actor identifier
- document identifier and revision
- opaque source booking/tour identifiers when necessary for traceability
- timestamp
- outcome
- reason code for voiding, regenerating, or superseding
- correlation identifier

Audit events must not include document body, customer notes, personal data, payment details, binary
artifact content, rendered text excerpts, names, email addresses, phone numbers, or external booking
references.

The first vertical slice stores immutable metadata-only audit records for 24 months. A daily retention
job purges records only after that period; database protections reject updates and pre-expiry deletion.

### Regeneration

Regeneration compares the draft's recorded source signals with current source signals and classifies
the result:

- no source change: regenerate the same output only when renderer/template metadata changed
- safe source change: create a new draft revision and preserve compatible staff overrides
- conflicting source change: create a new draft revision and require staff review of conflicting
  fields
- template change: create a new draft revision and require staff review before finalization

Approval and finalization check a document in a fixed order and stop at the first failure:

1. audit context, then the document lookup (`DocumentNotFound`)
2. payment-instruction workflow documents are rejected
3. lifecycle state: `InReview` to approve, `Approved` to finalize (`StateConflict`)
4. source freshness: the booking's current source version must equal the draft's
   (`DocumentErrors.SourceChangedSinceDraft`)
5. template freshness: the draft's stored template version must be the highest approved version in
   the in-code registry (`DocumentTemplates.Registry`, `DocumentErrors.TemplateChangedSinceDraft`)
6. approval only: the manual review requirement must be acknowledged (`ManualReviewRequired`)

Each rejection is a 409 conflict audited with reason `StateConflict`. To change a template, register
a new version and retire the old one; see [Template registry](#template-registry).

The Domain enforces the last two cases without a new lifecycle status. When a regenerated revision's
source version or template version differs from the revision it replaces, the new revision is marked
`RequiresManualReview` with the reasons `SourceChanged`, `TemplateChanged`, or both. A revision that
replaces one with an unacknowledged requirement keeps it. Approval of such a revision returns a
`409 Conflict` ("Acknowledge the changes before approving") until a reviewer who has the revision
`InReview` calls `POST /api/v1/documents/{id}/changes-acknowledged`. The acknowledgement clears the
requirement, keeps the recorded reasons, and writes an `AcknowledgeChanges` audit record with reason
code `ManualAcknowledgement`; rejected attempts record `DocumentNotFound` or `StateConflict`.
Acknowledging a revision with nothing pending returns `409 Conflict`. The document read model exposes
`requiresManualReview` and the typed `manualReviewReasons` flags (`SourceChanged = 1`,
`TemplateChanged = 2`) so reviewers can see the pending requirement. The Management Web notice names each
reason that applies and falls back to a generic sentence only when no reason is recorded.
While the revision is `InReview` and the requirement is pending, the Management Web document page shows a
"Manual review required" notice with an **Acknowledge changes** button and disables **Approve**; a
rejected acknowledgement shows the page's error alert.

A database restore can leave a lineage marked for regeneration when the replay of the disposition history
cannot reproduce a recorded finalization; see
[Replay after a restore](operations/document-retention-and-legal-hold.md#replay-after-a-restore). The
document read model exposes this as `requiresRegeneration` on the marked revision and on every older
revision of the lineage. Finalizing such a revision returns `409 Conflict`. The Management Web document
page shows a "Regeneration required" notice with a **Regenerate document** button and disables
**Finalize**. The payment instructions page shows the same notice on the revision and disables
**Finalize printable HTML**; **Select for regeneration** starts the new revision. A regenerated revision
carries no requirement, and finalizing it clears the mark. A sole Admin completes these steps alone.

## Privacy and security rules

- Do not put personal data in logs, telemetry tags, metric dimensions, URL paths, file paths, object
  names, queue names, exception messages, or audit payload bodies.
- Do not log request/response bodies for document generation, preview, finalization, or download.
- Classify all document fields by audience and privacy level before rendering.
- Enforce authorization on every draft, preview, finalization, artifact, and audit-read endpoint.
- Use mediated downloads or signed short-TTL URLs; never expose public storage URLs, and never log
  storage URLs.
- Encrypt persisted documents and artifacts using the platform's normal storage encryption.
- Do not send generated documents to third-party services unless a separate privacy and processor
  review approves that integration.
- Redact or omit sensitive personal data unless the document type has a documented operational need.
- Treat manual staff edits as potentially containing personal data.

See also [Privacy classification and redaction](privacy-classification.md).

## First vertical slice

Implement one customer-facing tour service contract draft.

Acceptance target:

- staff can generate a draft from one booking
- draft captures template version and source signals
- staff can edit only approved document fields
- staff can approve and finalize
- finalization creates one deterministic accessible HTML artifact payload
- finalized artifact is immutable
- regeneration after a source change creates a new draft revision
- audit records are emitted without document content or PII
- logs and telemetry contain only operation names, outcomes, and opaque identifiers

Recommended first slice boundaries:

- Document type: customer-facing tour service contract draft.
- Audience: customer.
- Source: one booking with linked customer, optional companion, tour summary, and payment state.
- Editable fields: customer-facing greeting, optional trip note, and support contact text.
- Non-editable fields: booking reference, per-traveler fields, tour dates, price summary, and payment
  state.
- Traveler fields: one field set for the primary customer (`primary-traveler-name`,
  `primary-traveler-bike-type`) and one numbered set per companion (`companion-traveler-1-name`,
  `companion-traveler-1-bike-type`), emitted only when the booking has that companion. Each is
  personal data bound to the booking and customer records. Missing or oversized traveler or tour
  data is a validation result, and bound traveler data is part of the source version.
- Locale: generation accepts an optional `locale` query value. When it is omitted, the template's
  declared locale (`en`) is used; an unavailable locale returns a validation result naming it and
  creates nothing. The locale comes from the selected registry entry, and no other locale is substituted.
- Output: one finalized deterministic HTML artifact payload; PDF rendering follows renderer selection.

## Implementation status and follow-up backlog

The items below track implemented first-slice work and follow-ups beyond this slice.

### 1. Define document draft model and privacy classification

- Add a document draft model with document type, audience, template version, source references,
  section fields, editable flags, review state, and revision number.
- Classify every field as operational data, personal data, sensitive personal data, or secret.
- Add tests that prevent unclassified fields from being rendered.

Acceptance criteria:

- Drafts cannot contain unclassified fields.
- Editable and non-editable fields are explicit.
- Source identifiers are opaque and do not include personal data.

### 2. Generate tour service contract draft

- Add a use case that builds a customer-facing tour service contract draft from one booking.
- Record source version/hash signals and template version.
- Exclude payment secrets and unnecessary personal data.

Acceptance criteria:

- Generated draft includes required customer-facing fields.
- Draft generation fails safely when required source data is missing.
- Draft generation fails closed while the Branding projection is `Recovering` and resumes only after
  projection, inbox, watermark, and reseed audit commit atomically.
- Logs contain no personal data.

### 3. Add manual review and editable-field update path

- Add review-state transitions and field-edit validation.
- Permit edits only to the document type's approved editable fields.
- Require reviewer identity and timestamp for approval.

Acceptance criteria:

- Non-editable field updates are rejected.
- Approval cannot happen from an invalid state.
- Audit events contain operation metadata only.

### 4. Render accessible PDF artifact

- Select the smallest renderer that can meet accessibility and deterministic-output requirements.
- Render the finalized draft to PDF.
- Add tests for renderer input and at least one stable boundary check for the artifact path.

Acceptance criteria:

- Output PDF is selectable text, not image-only.
- Renderer metadata includes template and renderer version without PII.
- File/object names contain no personal data.

### 5. Store finalized artifact and enforce download authorization

- Persist artifact metadata and binary storage reference.
- Enforce role, audience, purpose, and booking/document-scope authorization for preview,
  finalization, and download.
- Use mediated downloads or signed short-TTL URLs instead of direct public storage URLs.

Acceptance criteria:

- Unauthorized users cannot access drafts or PDFs.
- Finalized artifact is immutable.
- Download/view events are audited without content.

### 6. Implement regeneration and superseding

- Compare stored source signals with current source signals.
- Create a new draft revision for source or template changes.
- Mark older finalized revisions as superseded only after a newer revision is finalized.

Acceptance criteria:

- Regeneration never mutates a finalized PDF.
- Conflicting source changes require manual review.
- Superseded and voided states remain auditable.

### 7. Add retention and purge controls

- Add retention metadata for drafts and finalized artifacts.
- Add safe purge path for expired unfinalized drafts.
- Add legal-hold support before deleting finalized artifacts.

Acceptance criteria:

- Expired drafts can be purged without removing source records.
- Finalized artifacts are not deleted while under legal hold.
- Purge audit events contain no document content.

## Open questions

- Exact legal/accounting retention period for finalized travel documents.
- Which staff roles may view internal operations packets versus customer-facing packets.
- Whether final PDFs require PDF/A conformance in addition to tagged accessibility.
- Whether document delivery will be download-only or also sent by email in a later epic.
