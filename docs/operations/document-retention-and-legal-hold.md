# Document retention and legal-hold policy

| Attribute | Value |
| --- | --- |
| Status | Accepted |
| Policy identifier and version | `DOC-RET-1.0` |
| Supersedes | None |
| Superseded by | None |
| Authority reference | Product owner decision of 2026-10-27 |
| Owner | Product |
| Effective date | 2026-10-27 |
| Next review date | 2027-10-27 |

Allowed statuses are `Pending legal review`, `Accepted`, `Rejected`, and `Superseded`. `Accepted`
does not by itself claim legal compliance.

> This policy is a Product decision. It is not legal advice and makes no claim that the periods
> below satisfy GDPR, LGPD or any other jurisdiction's minimum or maximum. Counsel has not reviewed
> jurisdiction-specific exceptions. Add them as a new policy version when they are known.

Approver identities and any counsel analysis stay in an access-controlled system. This repository
records only the opaque reference above and non-confidential implementation context.

## Scope

The policy covers generated document drafts, staff overrides, source snapshots, finalized artifact
bytes and metadata, document lineages, document audit records, and document idempotency entries.

## Retention rules

| Record class | Trigger | Period | Disposition |
| --- | --- | --- | --- |
| Unfinalized draft and staff overrides | Creation, when never finalized | 30 days (`DocumentLimits.DraftRetentionDays`) | Deleted by a daily worker in batches of 50; empty lineages are removed. |
| Finalized, superseded and voided revisions | None | Kept indefinitely | Finalization clears `RetentionExpiresAt`. No automatic deletion and no deletion endpoint. |
| Document audit record | Audit event occurrence | 24 months (`DocumentAuditLimits.RetentionMonths`) | Deleted by a daily worker in batches of 500. Database protections reject updates, truncation and pre-expiry deletion. |
| Document idempotency entry | Completion, or start when never completed | 30 days (`DocumentCommandIdempotency.ReplayWindow`, equal to `DocumentLimits.DraftRetentionDays`) | Deleted by a daily worker in batches of 500. The stored key is a SHA-256 digest of the caller key, so the raw value is never persisted. A replay after the window is treated as a new request; a replay after its document is purged returns `404 Not Found`. Each entry records its document lineage as the retention owner when it starts. |
| Document audit purge evidence | Each audit-retention purge run | Kept indefinitely | Metadata only: system actor, correlation id, purged count, retention cutoff, outcome and time. It is not removed by the audit-retention worker. |
| Draft and idempotency purge evidence | Each draft or idempotency purge run | Kept indefinitely | Counts only: purge kind, purged count, held count, outcome (`Succeeded` or `Refused`) and time, in `DocumentRetentionPurgeRecords`. Written in the same transaction as the deletion. It is not removed by any worker. |

### Owners and rationale

| Record class | Owner | Rationale |
| --- | --- | --- |
| Unfinalized draft and staff overrides | Product | A draft is a working copy that can be regenerated from its booking source. Keeping it beyond the review window adds personal data without accounting or claims value. |
| Finalized, superseded and voided revisions | Product, with counsel for exceptions | A finalized artifact is the issued travel or payment document. Superseded and voided revisions show what was issued and when, which booking disputes, accounting and claims may need. No finite period is approved, so none is applied. |
| Document audit record and purge evidence | Product | Metadata-only evidence of who did what to a document. 24 months covers the review of booking and payment disputes the business expects; the evidence of each purge run carries counts only. |
| Document idempotency entry | Engineering | A replay guard for retried commands. It has no business use after the replay window. |

These periods are technical defaults chosen by Product. They are not legal or accounting advice.

Metadata-only audit records can contain linkable identifiers, which remain personal data where
re-identification is possible. Callers must not place personal data or secrets in idempotency keys.

The current HTML artifact body occupies a separate PostgreSQL row keyed by the opaque document
revision ID. Finalization records its byte length, SHA-256 digest, media type, and the deployed
Admin adapter and HTML renderer build versions. The media type describes the delivered HTML,
including for payment artifacts whose stored bytes are encrypted. Admin verifies length and
digest before delivery or decryption.

Each finalized revision records `DOC-RET-1.0` and a null expiry, which together represent
indefinite retention.

A future PDF renderer or object store needs a new policy version before it holds finalized artifacts.

### Artifact integrity reconciliation

SharedKernel owns the reusable PostgreSQL reconciliation check. The operator report depends on
adopting a reader through the [pinned SharedKernel candidate workflow](../sharedkernel/development.md#stage-the-candidate).
Admin supplies the revision and body mappings and includes all revisions with a finalization
timestamp. This covers superseded and voided revisions as well as active versions. Delivery
continues to validate each served artifact independently of the operator report.
[Private operator command](../../src/ViajantesTurismo.DatabaseInitializer/README.md#finalized-artifact-integrity-report)

Branding is captured onto each revision (name, colors, fonts, version and source revision) and the
finalized HTML is stored as bytes, so later branding changes and regeneration never alter a finalized
artifact. The logo is embedded: at capture the Admin Branding projection's stored WebP bytes (at most 40 KiB)
become a `data:image/webp;base64,...` URI that must pass the SharedKernel raster data-URI check. The document stores
that URI, so the finalized HTML contains the image itself, and the logo SHA-256 (not an address) is part of the
recorded branding version. A projection without a logo yields a brand-name-only header. Admin-typed, root-relative
and external logo addresses are never captured and are never rendered, so opening an artifact loads nothing from a
third party or from the Admin host, and replacing or deleting the logo later does not change a finalized artifact.
The captured branding of a revision holds only a validated raster data URI or null, of at most 60,000 characters
(`DocumentLimits.MaxBrandingLogoUriLength`). Each captured revision can carry up to about 54 KB of logo text.

## Legal hold

Finalized artifacts are kept indefinitely, so a hold has nothing to restrain among them today. A hold restrains the
purges that do exist: unfinalized drafts, document audit records and document idempotency entries. A hold on any
lineage linked to a data subject also refuses that subject's erasure; see [Data-subject requests](data-subject-requests.md).

### Hold model

- Holds use the SharedKernel `DispositionHold` packages. The hold table is `disposition_hold.holds` in the Admin database.
- A hold has an opaque scope, a neutral basis (`LegalClaim`, `LegalObligation`, `DataSubjectRestriction`,
  `RegulatoryInquiry` or `Investigation`), an opaque purpose code, an opaque reference to the authorizing record, the placing
  actor, effective, review and optional expiry dates, and one explicit release with the releasing actor and an opaque reason code.
- The scope kind is `document-lineage` and the key is the lowercase 32-digit (`N` format) lineage identifier. Every text
  field accepts only ASCII letters, digits and `. _ : -`. Callers must not derive codes from names, e-mail addresses or
  document numbers. Rejected requests never echo the submitted value.
- A hold restrains deletion only. It does not freeze edits to a draft.
- A hold also keeps the travellers of the source booking in place: adding, replacing or removing the companion is
  `409 Conflict` while any document lineage of the booking is held. See the
  [erasure rules](data-subject-requests.md#erasure-rules).
- API (Admin, version 1): `POST /api/v1/documents/{id}/holds`, `GET /api/v1/documents/{id}/holds`,
  `POST /api/v1/documents/{id}/holds/{holdId}/release`, `POST /api/v1/documents/{id}/holds/{holdId}/release/approve`
  and `POST /api/v1/documents/{id}/holds/{holdId}/release/withdraw`, where `{id}` is any revision of the lineage. The
  caller chooses the identifier of a new hold and of a release request, so a request sent again is `409 Conflict` with
  the code `already_created` and adds nothing. A release of a released hold, a second request while one is pending,
  and an approval or a withdrawal without a pending request are `409 Conflict`; a hold of another lineage is
  `404 Not Found`. A pending request is returned as `pendingRelease` on the hold.
- A hold has one release request at a time, and a request has a version. Of two decisions at the same time, for example an
  approval and a withdrawal, only the first is stored. The other is `409 Conflict` with the problem code
  `concurrency_conflict`. Read the hold, then decide again.

### Hold audit evidence

- Placing a hold, requesting a release that needs approval, withdrawing that request, and releasing a hold each add exactly
  one `DocumentAuditRecords` row (`PlaceHold`, `ProposeHoldRelease`, `WithdrawHoldRelease`, `ReleaseHold`) in the same
  transaction as the hold change. An audit record that
  cannot be formed persists nothing, so no hold changes without its record.
- The row carries the opaque actor, correlation id, document id, hold id, hold basis name and a bounded audit reason code
  (`ManualHoldPlacement`, `ManualHoldReleaseProposal`, `ManualHoldReleaseWithdrawal`, `ManualHoldRelease`). It never carries
  the purpose code, authority reference, release reason code or any request text. `HoldBasis` accepts ASCII letters only, at most 64 characters.
- A rejected request (unknown document, unknown or foreign hold, repeated placement, double release, invalid field) changes
  no hold and adds one `Rejected` row with `DocumentNotFound`, `HoldNotFound`, `StateConflict`, `ValidationRejected` or, for a release approval
  that needs a different active staff member, `IndependentApprovalRequired`. A rejected withdrawal is a `Rejected`
  `WithdrawHoldRelease` row with one of the first four codes. A decision that lost a race is a `Rejected` row with
  `StateConflict`. A request refused by
  authorization never reaches the handler and adds nothing, like every other document route.
- Hold placement and release run at read committed. Their rejection audits are written in a fresh scope after rollback.
  Placement and purge use the same scope lock when they operate on the lineage.
- The rows are stamped with the document lineage and follow the 24-month audit retention; a hold on the lineage restrains
  their purge like any other audit row.

### Who may place and release

- Permission `document.hold` covers placing, requesting, approving and withdrawing release, and listing. By default only the `Admin`
  role holds it; `Operator` and `Reader` do not, and `document.manage` does not imply it. No separate hold operator,
  release reviewer or audit reviewer role exists.
- The placing, requesting and approving actors are the opaque subject identifier of the authenticated principal. They are
  never read from the request body.

#### Release follows the company's staffing

Release can enable the next scheduled purge. Whether it needs a second person depends on how many people the Admin-managed
**Staff** directory lists as active at decision time. The initial member is registered when an Admin opens the **Staff**
page or makes the first decision that reads the count, not at sign-in, so a fresh installation counts one.

Register only people who hold the `Admin` role as staff. The directory cannot see roles, and every active member counts. An
`Operator` or `Reader` registered as staff turns on the second-person requirement, and nobody can satisfy it because only an
`Admin` holds `document.hold`. The **Staff** page warns about this above the registration form. To recover, deactivate the
member who cannot act: every pending release then completes with the sole Admin. The control looks only at the staff active
now, so a release requested while two or more members were active needs no second person once one member is active. This also
means an Admin can bypass the control by deactivating the other member. The deactivation is audited in
`staff.directory_audit`, and the owner accepts the bypass because the company runs with one Admin. A sole Admin can place,
request, withdraw and release holds alone, and can deactivate any member except the last; a sole Admin cannot obtain a second
person's approval, because none exists.

- **One active staff member:** the sole Admin places and releases holds alone. A release still requires an opaque reason
  code and writes the full audit trail. A self-approval ban isn't applied because no second person exists. The release
  request is stored as approved by the same actor and records the active staff count of one.
- **Two or more active staff members:** a release request keeps the hold in effect and records the requester, reason code
  and count. A different active staff member must approve it through
  `POST /api/v1/documents/{id}/holds/{holdId}/release/approve`. The proposer's own approval, and an approval by a deactivated
  member, is `409 Conflict` with a `Rejected` `ReleaseHold` audit row and reason code `IndependentApprovalRequired`; the hold
  stays in effect.
- **Withdrawing a pending request:** the requester, or any other holder of `document.hold`, withdraws it through
  `POST /api/v1/documents/{id}/holds/{holdId}/release/withdraw`. The hold stays in effect. The request row is removed, and
  the `ProposeHoldRelease` and `WithdrawHoldRelease` audit rows keep the record of both steps. A new release can then be
  requested, and the staffing at that later instant decides whether it needs a second person.

A hold is released only in the transaction that also persists the approval and its `ReleaseHold` audit row. If the
approval or the audit cannot be saved, the transaction rolls back and the hold keeps restraining purge. Existing holds keep
their effect through the migration that adds release requests, and until a release is approved under these rules.

Staff directory changes are audited in `staff.directory_audit` without names or subjects. Assign the application `Admin`
role at the identity provider and record role assignments and removals there. The Admin API maps validated claims to
application permissions in `AdminAuthorization.PermissionsByRole`.

The controller owns operational decisions. Consult the data protection officer or other appointed adviser
on applicable authority, independence and conflicting duties. Counsel confirms hold bases, evidence the
reviewer needs, expiry or release restrictions, and any travel-specific obligations before rollout.
[European Data Protection Board guidance on DPO duties](https://www.edpb.europa.eu/sme/be-compliant/data-protection-officer_en),
[Brazil LGPD](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm)

### Management UI

- The document details page (`/documents/{id}`) shows each hold's state, basis, review date and recorded actors, and states
  that an active hold blocks deletion, disposition after voiding and anonymization. Admins place a hold through a form
  (basis, purpose code, authority reference, review date, optional expiry) with an explicit confirmation step, and release
  one through a modal dialog that restates the document and hold identifiers and requires an opaque reason code. While
  two or more staff members are active, the hold shows the pending request, an **Approve release** action for a different
  active member and a **Withdraw request** action that keeps the hold and allows a new request.
- The holds overview (`/documents/holds`, Admin only) lists active, overdue-review and recently released holds (the last 30
  days), filterable by basis and paged. It shows the opaque lineage identifier and links each row to the document page
  of the newest revision (`documentId` in the API item). A lineage with no remaining document, for example one already
  purged, is listed without a link and `documentId` is `null`.
- The UI sends and shows opaque codes, dates and subject identifiers only. A hold takes effect when it is placed; the API has
  no separate effective date.

### Retention and projection dispatch

| Operation | Classification and dispatch |
| --- | --- |
| Expired document drafts | Command. The Admin draft retention job sends `PurgeExpiredDraftsCommand` through the scoped `ISender`. |
| Expired document audits | Command. The Admin audit retention job sends `PurgeExpiredDocumentAuditsCommand` through the scoped `ISender`. |
| Expired idempotency entries | Command. The Admin idempotency retention job sends `PurgeExpiredDocumentIdempotencyEntriesCommand` through the scoped `ISender`. |
| Branding settings projection | Worker projection. The Admin Integration Event Worker delivers the event to `BrandingSettingsChangedIntegrationHandler` and the projection applier through its inbox and event delivery pipeline. |

The purge handlers return a `Result` with `DocumentPurgeCounts`, so the Admin transaction behavior runs them like every
other command: the hold check, the deletion and the evidence of the successful run share one read committed transaction.
`DocumentMaintenanceDrain` sends the purges. When one fails, its transaction has rolled back, and the drain sends
`RecordRefusedDocumentPurgeCommand` or `RecordFailedDocumentAuditPurgeCommand` to store the evidence.

Draft generation and regeneration claim their idempotency key in the same transaction. The claim, its
completion, the document changes, and the success audit commit together. A failure rolls the claim back,
so the key is free for the next attempt.

### Purge behavior and the hold check

- Every purge (draft, audit and idempotency) loads its candidates, asks `IDispositionHoldGuard.Check` about the candidate
  lineage scopes, and deletes inside the transaction of its command at read committed. The package refuses any other
  isolation level and refuses to answer outside a transaction. The draft purge is SharedKernel's
  `DocumentWorkflowStore.PurgeExpiredDrafts`.
- Held candidates are skipped and counted. Every purge records the count (`HeldCount`) in its evidence row; the draft and idempotency purges also log
  it. No data-subject identifier is logged.
- If hold state cannot be determined (`DispositionHoldStateUnknownException`), the purge deletes nothing. Each purge records
  `Refused` evidence and fails; the worker retries on its next run. The audit purge also records `Rejected` evidence for any
  other failure.
- A purge takes no lock against other commands. It raises the version of each affected lineage before it deletes drafts, so a
  command that read the lineage earlier fails with `concurrency_conflict`, and a revision that another command commits while
  the purge runs is kept. A purge that loses a race removes nothing, and the next run retries.
- `Check` and the placement of a hold take the same scope lock of the hold package, which orders a new hold against a purge of
  the same lineage. Every purge first checks all its candidates together, so it takes the scope locks in one order.
- Held rows cannot starve a batch. The audit and idempotency purges leave lineages with an effective hold out of the candidate
  query before the batch limit; the draft purge reads the next page until a page holds a draft it may delete. The guard check on
  the candidates stays the authoritative decision.
- Audit records store their lineage so a hold placed after a revision was purged still covers that revision's audit records.
  Every record is stamped when it is inserted: the lineage of its document, `Guid.Empty` (no lineage) when the document does not
  exist at write time, or null only when the record names no document. The immutability trigger rejects every UPDATE and TRUNCATE,
  and the check constraint `CK_DocumentAuditRecords_DocumentLineageStamped` (`DocumentId IS NULL OR DocumentLineageId IS NOT NULL`)
  makes an unstamped record that names a document impossible.
- A request naming a document that does not exist is audited without a document identifier: the record keeps the operation, the
  actor, the `DocumentNotFound` reason and the correlation, and names no resource. The domain rejects a `DocumentNotFound`
  rejection that carries a document, booking or revision identifier, and `DocumentAuditWriter` drops them before it creates the
  record. An identifier that resolved to no document belongs to no lineage, so no hold has anything to cover, and a purged
  revision of a held lineage cannot leave an audit record that a later hold cannot reach. A request that did load its
  document before a concurrent purge still stamps the lineage it loaded, because the stamp reads the tracked revision first. The
  `Guid.Empty` stamp marks only a document that vanished between that read and the save.
- The held counts of the audit and idempotency purges come from the pre-filter (effective holds by the database clock) plus any
  candidates the guard then reports as held, so a hold placed during the run is counted too. The draft purge counts the expired
  drafts of every lineage that the guard reported as held during the run.
- Idempotency entries record the document lineage as their retention owner when they start (`IIdempotencyStore.TryStart` with
  the lineage id in `N` format), so a hold keeps them after the revision rows were purged. The purge reads the owner
  column. An expired entry in a document scope without an owner is retained, counted as unattributed and logged as a count
  (fail-closed) instead of being purged. Entries outside document scopes are never touched by this purge.
- The purge calls SharedKernel `IIdempotencyRetentionStore.PurgeExpiredThroughReporting` with the document scope prefix, so
  the payment entries that share the table are never read, counted or deleted. The store reports each deleted entry inside the
  purge transaction, and the purge records it in the [disposition history](#disposition-history).

### Not done

- Backup rotation, backup and WAL expiry, and where the exported history file is kept. See
  [External prerequisites](#external-prerequisites). The application side of the restore replay exists:
  see [Operator surface](#operator-surface).
- A finite retention period or a deletion workflow for finalized artifacts. A future deletion workflow must check holds.
- Retention periods, jurisdiction-specific rules and review reminders.

## Restore suppression

A restored backup brings back every record that a purge, an erasure or a hold change removed or
altered after the backup was taken. Matching purge counts don't prove that the same records survived.
A local PostgreSQL rehearsal showed this: a source and a stale restore both purged two audit records
and skipped one held record at the same cutoff, yet they kept different audit records. Replaying only
the later hold changes is also not enough. A hold placed after a purge then protects a record that the
source had already removed.

### Disposition history

The Admin database keeps an append-only history of document dispositions in the
`disposition_history` schema. Each change writes its entry in the same transaction as the change:

| Entry kind | Written by | Records |
| --- | --- | --- |
| `HoldPlaced` | Hold placement | Hold ID, lineage, basis, purpose code, authority reference, placing actor, placement, effective, review and expiry times |
| `HoldReleaseProposed` | Release request, pending or approved at once for a sole Admin | Hold ID, request ID, lineage, requesting actor, release reason code, active staff count and time |
| `HoldReleaseWithdrawn` | Withdrawal of a pending release request | Hold ID, request ID, lineage, withdrawing actor and time |
| `HoldReleased` | Sole-Admin release, or approval by a second active staff member | Hold ID, request ID, lineage, releasing actor, release reason code, active staff count at approval and time |
| `DraftRevisionPurged` | Draft retention purge | Removed revision ID, lineage and time |
| `DraftRevisionErased` | Approved data-subject erasure | Removed revision ID, lineage and time |
| `AuditRecordPurged` | Audit retention purge | Removed audit record ID, the stamped lineage (or none) and time |
| `IdempotencyEntryPurged` | Idempotency retention purge | Stored scope and key of the removed entry, its owning lineage (or none) and time |
| `CustomerAnonymized` | Approved data-subject erasure | Customer ID, the reason code `SubjectErasure` and the anonymization time |
| `BookingStaffTextErased` | Approved data-subject erasure | Booking ID, the reason code `SubjectErasure` and time |
| `RevisionFinalized` | Finalization of an approved revision, also of payment instructions | Revision ID, lineage, the SHA-256 digest of the sealed artifact, the reason code `ApprovedRevisionFinalized` and the finalization time |
| `RevisionVoided` | Void of a finalized revision, also of a payment instruction, and an approval withdrawn after finalization | Revision ID, lineage, the reason code `AdministrativeVoid` or `ApprovalWithdrawn` and the time of the void |
| `SubjectRequestOpened`, `SubjectIdentityVerified`, `SubjectAccessExportDelivered`, `SubjectErasureRequested`, `SubjectErasureCompleted`, `SubjectErasureRefused`, `SubjectRequestRejected` | Each change to a data-subject request case | Case ID, the subject's customer ID, the right exercised, actor and time. Also the verification method, the staff count of an erasure request or decision, the refusal reason or the rejection reason code |

Entries hold only opaque identifiers and codes, the same values as the hold table and the audit trail.
They never hold document content, names or request text. An erasure writes one `CustomerAnonymized` entry for the
profile and one `BookingStaffTextErased` entry for every booking that names the subject, whether or not the
booking still had notes or a discount reason. These entries name the customer or the booking and nothing of what was
erased. An idempotency entry's stored key is already the
SHA-256 digest of the caller key, and its target ID is derived from the stored scope and key. The
idempotency purge receives the entries it deleted from SharedKernel `PurgeExpiredThroughReporting` and
saves their history entries in the purge transaction, so a rolled-back purge records nothing. Database
triggers reject `UPDATE`, `DELETE` and `TRUNCATE` on both history tables for every role. The rollback of
the `InitialAdmin` migration refuses to run while either history table holds a row.

Every release request writes a `HoldReleaseProposed` entry, also the one a sole Admin's release
approves at once. The release entry names the request it decided, so the replay restores the request
together with its approval.

A finalization writes a `RevisionFinalized` entry in the transaction that seals the artifact. The entry
holds the digest of the sealed bytes, not the bytes, and no actor. The payment instruction workflow
writes the same entry for the encrypted artifact it seals.

A void writes a `RevisionVoided` entry in the transaction that voids the revision. The entry holds the
reason code and the time. It holds no actor and no document content. The payment instruction workflow
writes the same entry for a void, and for an approval that is withdrawn after finalization.

Every command that changes a [data-subject request case](data-subject-requests.md) writes one entry per
change in the transaction that saves the case. A sole Admin's erasure writes the request and its
decision. The subject's customer ID and the case ID are the only identifiers of a person or a case in
these entries. They don't hold the case reference, the evidence reference, the date the request
arrived or the outcome counts.

The history doesn't yet cover these changes:

- **The restricted references and the receipt of a data-subject request case.** The replay restores the
  state of a case, not what the history leaves out. A case opened after the backup point comes back
  with the placeholder reference `restored:<case ID>` and its opening time as the receipt date. A
  verification comes back without its evidence reference, and a completed erasure without its outcome
  counts. Find the restricted case record by the case ID.
- **Drafts, field edits, reviews and approvals made after the backup point.** They are ordinary data
  that the restore loses. The history records what happened to a finalized artifact, not how the draft
  reached it.
- **Audit records written after the backup point.** This covers `DocumentAuditRecords` and
  `privacy.subject_request_audit`. The restore loses them, and the application cannot close this limit:
    - The audit trail is the evidence. A second copy in the same database is lost with the same restore.
    - The history is kept indefinitely and audit records for 24 months. A copy of the audit in the
      history would outlive the audit retention.
    - The replay restores state. It writes no audit record for a replayed change, so the trail of the
      restore never claims that an actor did that change there. The operator replay writes one record
      of the replay itself (`ReplayDispositionHistory`), which names the Admin who ran it and no document.

  The audit records need their own copy outside the backup. See
  [External prerequisites](#external-prerequisites).

### Completeness watermark

A watermark in `disposition_history.watermarks` states that the history holds every entry that
occurred at or before its `CompleteThrough` instant. It also records who verified that and when. A
watermark must be at least the settling period (`DocumentDispositionLimits.WatermarkSettlingPeriod`,
15 minutes) older than its recording time, so no entry before it can still be uncommitted. A watermark
can never move earlier than the latest one. The `RecordDocumentDispositionWatermarkCommand` records it;
an Admin sends it through `POST /api/v1/operations/disposition-history/watermarks`.

### Replay after a restore

`ReplayDocumentDispositionHistoryCommand` takes the backup point from the backup's own metadata. It
also takes a snapshot of the authoritative history: every entry since a start point, plus the latest
watermark. The replay refuses and changes nothing in these cases:

- The snapshot has no watermark, or its watermark ends before the backup point.
- The snapshot starts later than one settling period before the earlier of the backup point and the
  newest entry the restore already holds. This protects against a stated backup point that is later
  than the real one.
- The restore holds a history entry from the snapshot period that the authoritative copy lacks. The
  copy is then not authoritative.
- The restore contradicts the history. For example, it lacks a hold that the history releases, it
  finalized a revision that the history removed, or it holds another pending release request for a
  hold whose request the history records.

Otherwise the replay applies, in the order they occurred, every covered entry that the restore lacks.
Entries with the same time apply in the order one change writes them: a placement, a release request,
a withdrawal, a release, then removals, erasures and finalizations, then a void.
It re-creates a hold with its recorded ID, releases a hold as recorded, and removes recorded revisions,
emptied lineages, audit records and idempotency entries, the last by their stored scope and key.
It makes a recorded release request pending again with its recorded ID, requester, reason code and
staff count, and removes a request the history records as withdrawn. A recorded release also decides
its request with the recorded approver, time and staff count. The staffing rule was decided at the
source, so the replay does not evaluate it again. A hold placed after the backup point takes its later
request and release in the same replay.
It anonymizes a recorded customer with the recorded time and clears the notes and the discount reason
of each recorded booking. A customer or booking that the restore lacks, or that is already erased, is
left as it is.
It handles a recorded finalization by content, never by status:

- It renders the restored draft the way finalization does and compares the SHA-256 digest with the
  recorded one. When they match, it seals the revision again with the recorded time and supersedes the
  older finalized revision. The source decided the review and the approval, so the replay does not ask
  for them again.
- When they differ, it finalizes nothing. This is the case when the draft was edited after the backup
  point, when the restore lacks the revision, when the template version is no longer registered and for
  every payment instruction, whose artifact is sealed encrypted. The replay marks the lineage for
  regeneration (`document_workflow.lineages.RegenerationRequiredRevisionId`), supersedes the finalized revisions
  that the lost finalization superseded at the source, and counts the entry as `RegenerationRequired` in
  its report. The marked revision and every older one can no longer be finalized: a later attempt is
  `409 Conflict`. The document read model reports `requiresRegeneration` for these revisions, and the
  Management Web document page and payment instructions page show a notice with the regenerate action.
  Staff regenerate the document, and finalizing the new revision clears the mark. See
  [Regeneration](../generated-travel-documents.md#regeneration).
- When the restore lacks the lost revision, that revision was generated after every revision the
  restore holds. None of the held revisions can be finalized any more, also not an older draft with a
  higher number than the last finalized revision. The read model reports `requiresRegeneration` for
  all of them. Only a revision regenerated on the restore can be finalized.
- A lineage that the restore lacks entirely has nothing to mark. The report still counts it.
- A restore that already finalized the revision with other content contradicts the history and refuses
  the replay.

It voids a revision that the history records as voided, with the recorded reason and time:

- A void follows a finalization of the same time, so a revision that was finalized and voided after the
  backup point is sealed first and then voided. The restore never presents it as issued.
- A revision that the restore lacks, or that is already voided, is left as it is.
- A revision whose recorded finalization the replay could not reproduce is not finalized on the
  restore, so there is nothing to void. Its lineage stays marked for regeneration.
- A revision that the restore holds and never finalized, without that mark, contradicts the history and
  refuses the replay.
- The replay writes no audit record for the void. See the limit on audit records above.

It applies the recorded changes of a data-subject request case in the order they happened. A recorded
opening creates a case that the restore lacks. Each later entry moves the case to the recorded status
with the recorded actor, time and staff count: verified, erasure requested, completed, refused,
rejected or export delivered. The staffing rule and the retention exceptions were decided at the source,
so the replay does not evaluate them again. A restored pending erasure keeps the rule it was requested
under: with two or more active staff members, a different member approves it on the restore. A change
of a case that the restore lacks, or that is not in the status the change starts from, contradicts the
history and refuses the replay.

It copies the applied entries and the watermark into the restore's own history in the same transaction.
Entries after the watermark are counted and left unapplied; record a later watermark and run the replay
again. A repeated replay changes nothing. The report contains counts only.

Run the replay on the restored database while document maintenance is paused. Then resume maintenance
so the normal purges run under the replayed hold state. Hosted PostgreSQL tests restore file-level
copies of a source database. They show that a stale restore and a restore that replays only the hold
changes keep different records, and that the full replay reproduces the source's surviving records,
holds and history. They also show that an idempotency entry purged after the backup point comes back with
the restore until the replay removes it again: `DocumentDispositionReplayPostgreSqlTests`.
`SubjectErasureReplayPostgreSqlTests` restores a copy taken before an erasure. The copy brings the
profile, the staff text and the erased draft back. A replay whose watermark ends before the erasure
leaves them, and the covering replay erases them again.
`DocumentHoldReleaseRequestReplayPostgreSqlTests` restores copies taken before a release request, a
withdrawal and an approval. After the replay the restore holds the same release requests as the source,
with one and with two active staff members, and a restored pending request can be approved.
`DocumentFinalizationReplayPostgreSqlTests` restores copies taken before a finalization. An unchanged
draft is sealed again with the bytes, the digest and the time of the source. A draft that was edited
before it was finalized stays unfinalized, its lineage is marked and a later finalization of that
revision is refused.
`DocumentVoidReplayPostgreSqlTests` restores copies taken before a void. The copy brings the revision
back finalized and downloadable. A replay whose watermark ends before the void leaves it, and the
covering replay voids it with the reason and the time of the source. A revision that was finalized and
voided after the backup point is voided on the restore.
`SubjectRequestCaseReplayPostgreSqlTests` restores copies taken before cases changed. After the replay
a completed erasure, a delivered access export and a rejected case show the status, actors and times of
the source. An erasure requested with two active staff members waits for the second member again.

### Operator surface

Three Admin API operations expose the mechanism. All need the permission `operations.disposition-history`,
which only the `Admin` role holds, so one person with the Admin role can run a restore alone.

| Operation | Request | Result |
| --- | --- | --- |
| `POST /api/v1/operations/disposition-history/watermarks` | `{ "completeThrough": "<UTC instant>" }` | The recorded watermark. `400` when the point is not settled, `409` when it is before the latest one |
| `POST /api/v1/operations/disposition-history/export` | Optional `since=<UTC instant>`; without it the whole history | A JSON attachment. `409` without a watermark or when the history is too long for one file |
| `POST /api/v1/operations/disposition-history/replay` | Required `backupPoint=<UTC instant>`; the file as the `application/json` body | A summary: totals, counts per kind and the lineages marked for regeneration |

Instants use the ISO 8601 round-trip form with a `Z` or `+00:00` offset. The application only produces
and consumes the file. Where the file is kept, how it gets there and who may read it is a deployment
decision; the application assumes no storage product.

**The Management Web page.** An Admin runs the three operations on the **Disposition history** page
(`/operations/disposition-history`, in the navigation for the `Admin` role only), so no one has to
call the API by hand. One person with the Admin role can do everything on it.

- Instants are typed in UTC as ISO 8601 with a trailing `Z`, for example `2026-11-30T09:00:00Z`. The
  page refuses a local time or another offset instead of converting it.
- **Record a watermark** sends the typed point and shows the recorded one.
- **Download export** is an ordinary form post with an antiforgery token to
  `POST /operations/disposition-history/export` on Management Web. That endpoint needs the Admin role,
  calls the export operation and streams the response to the browser as an attachment with `no-store`
  and `nosniff`. It does not hold the file in memory. No script takes part, so the download works under
  the content security policy of Management Web. The optional **Start** field is the `since` of the
  operation.
- **Confirm replay** streams the selected file to the replay operation with the typed backup point.
  The page accepts a file of up to 8 MiB, the same limit as the API; the API limit, scan and
  verification are the control. Leaving the page cancels a replay that is still being sent.
- The **Replay summary** shows the totals, the counts per kind and the lineages to regenerate by their
  opaque identifier. Management Web has no page addressed by a lineage identifier, so the list has no
  links; the document page and the payment instructions page of an affected document show the
  regenerate notice.

The page shows fixed texts for refusals and nothing from the API response or the file:

| Refusal | What the page tells the operator |
| --- | --- |
| Watermark `400` | Choose a UTC instant at least 15 minutes in the past |
| Watermark `409` | Choose a point at or after the latest watermark |
| Export `409` | Record a watermark first; with one, enter a later start, or the deployment has no signing key |
| Export `400` | Enter another start or leave it empty |
| Replay `400` on the file | Send the unmodified export and check that the deployment holds its signing key |
| Replay `400` on `since` | The file starts too late for the backup point; send an export of the whole history |
| Replay `400` on `backupPoint` | Enter the recovery point from the backup's own metadata |
| Replay `409` | Nothing changed; send the newest export and follow the restore runbook |
| Replay `413` | The file is larger than 8 MiB; send an export from a later start |
| Replay `415` | Select the `.json` export |
| Replay `503` | The malware scanner is unavailable and nothing changed; try again later |
| `429` on any operation | Wait a minute and try again |
| `401` or `403` on any operation | The operations are unavailable for this session; the page removes its forms |
| Timeout or transport failure of a replay | The outcome is unknown; send the same file again, because a repeated replay changes nothing |

A refused export returns the browser to the page with a reason code in the `export` query parameter
(`invalid-since`, `refused-since`, `conflict`, `denied`, `busy` or `unavailable`).

**The file.** It is one JSON object with these members:

- `format` (`viajantes-turismo.document-disposition-history`) and `formatVersion` (`2`). Version 1 had
  no authentication tag and is refused.
- `exportedAt` and `since`.
- `watermark`: identifier, `completeThrough`, recorder and recording time.
- `entryCount` and `contentSha256`.
- `keyId` and `authenticationTag`: the identifier of the signing key, never the key, and the tag.
- `entries`: every entry from `since` that the watermark covers, in replay order.

`contentSha256` is the SHA-256 of every field in a fixed order;
`DocumentDispositionHistoryExport.ComputeContentSha256` documents the order and the encoding. One file
holds at most 10,000 entries and 8 MiB. The export counts the entries before it reads them and refuses
a longer period; export it in pieces with `since`.

**What the file contains.** Identifiers, codes and times only, exactly what the history stores:

- Entry, hold, revision, lineage, audit record, booking, release request and case identifiers.
- Kind names, hold basis, purpose code, authority reference and reason codes.
- The digest of a sealed artifact, and the scope and digested key of a purged idempotency entry.
- Staff counts and times.

It holds no names, contact details, free text or document content. It does hold opaque identifiers of
people: the subject of staff members as actor and recorder, and the customer identifier of an erasure
or a data-subject request case. Purpose codes and authority references are whatever staff entered when
they placed a hold. Treat the file as confidential personal data: encrypt it and limit who can read it.

**The file is signed.** The hash alone only detects damage: anyone can restate it for changed content.
So every export also carries `authenticationTag`, an HMAC-SHA-256 under a secret the deployment holds
and the database does not. The tag covers the key identifier and the same fields as the hash, which
include the format, the version, the watermark and the entry count. The replay recomputes the tag and
compares it in fixed time.

- **Configuration.** `Documents:DispositionHistory:Signing:KeyId` names the key and
  `Documents:DispositionHistory:Signing:Key` holds at least 32 random bytes as base64. See
  [Configuration](../CONFIGURATION.md#production-runtime-configuration).
- **No unsigned mode.** Outside Development the Admin API does not start without a key. In Development
  it starts, and the export and the replay answer `409` until a key is set. The AppHost generates a key
  for each local run.
- **Rotation.** Set a new `KeyId` and `Key`, and list the previous pair under
  `Signing:VerificationKeys`. New exports use the new key; files signed with a listed key still replay.
  Remove a listed key only when no file signed with it is needed any more.
- **After a restore.** The restored environment needs the same key, or the key listed for verification.
  Keep the key with the deployment's secrets, apart from the database and from the export files.
- **Why not ASP.NET Data Protection.** Management Web keeps its Data Protection key ring in the
  Management security database, which a restore also rolls back, and the Admin payment key ring is a
  directory bound to payments. A key ring that the restore replaces cannot vouch for a file that must
  survive the restore.

**What signing does not cover.** It stops a file written or changed by someone who does not hold the
key, for example someone who can write to the file store. It does not stop an Admin who can also read
the deployment's secret: that person can sign any file. That case stays with the procedural control,
the review of the replay summary by a second member, and with keeping the secret away from staff
accounts.

**What the replay refuses.** Nothing changes when it refuses. Each refusal from the format check down
writes a rejected `ReplayDispositionHistory` audit record; the first two rows are refused before that.

| Refusal | Response |
| --- | --- |
| Not JSON, empty, over 8 MiB, or not an export | `415` for another media type, otherwise `400` |
| The malware scanner rejects the file, or cannot judge it | `400`, or `503` |
| Another format name or version | `400` on `formatVersion` |
| Entry count or content hash does not match | `400` on `contentSha256` |
| No tag, or a tag that does not verify under the key the file names | `400` on `authenticationTag` |
| The file names a key that is not configured | `400` on `keyId` |
| No signing key is configured (Development only) | `409` |
| An entry the application could not have recorded, a repeated entry, or an entry outside the exported period | `400` |
| The watermark of the file ends before the backup point | `409` |
| The file ends before the watermark the database already holds (an older file) | `409` |
| The database holds history from the exported period that the file lacks | `409` |
| The file starts too late for the backup point | `400` on `since` |
| The restored state contradicts an entry | `409` |

A repeated replay of the same file applies nothing and reports every entry as already present.

**No second person in the application.** The replay re-applies changes that already passed their own
control on the source: a release that needed a second member carries that approval in its entry, and a
restored pending erasure still waits for a second member. The comparable recovery operations (Branding
projection recovery, maintenance and messaging controls) are also Admin-only, confirmed and audited
without a second person. A recovery must also work when only one person is available. The default in
[Default decisions for owner review](#default-decisions-for-owner-review) stays: with two or more
active staff members, a different member reviews the replay summary before maintenance resumes. That
review is procedure, not enforced by the application. A file forged without the signing key is refused;
see the limit of signing above. Whether to enforce the second person in the application stays an open
owner decision.

### Restore runbook

Before a restore is ever needed:

1. Set the signing key in the deployment's secret store and keep it apart from the database, its
   backups and the export files.
2. Record a watermark on a schedule the deployment chooses, on the **Disposition history** page or
   through the API. Choose a point at least 15 minutes in the past. Whoever records it states that the
   history up to that point is committed.
3. Export after each watermark (**Download export** on the page). Keep the file outside the database
   backup it must correct, so that losing or restoring the database does not lose the file.
4. Keep exports so that one file, or files with overlapping periods, reach back to at least 15 minutes
   before the oldest backup that may be restored. The simplest schedule exports the whole history.

After a restore:

1. Keep the restored application closed to staff and keep document maintenance paused. Record nothing
   new until the replay completes. A history entry written on the restore before the replay makes the
   replay refuse, because the file lacks it.
2. Read the recovery point from the backup's own metadata. Check that the restored environment has the
   signing key of the export, as its current key or as a verification key.
3. Send the newest export to the replay with that point as `backupPoint` (**Confirm replay** on the
   page). With several files, send them oldest first.
4. Read the summary. For each lineage in `regenerationLineageIds`, regenerate the document.
5. With two or more active staff members, have a different member review the summary.
6. Resume document maintenance, then open the application.

Changes made on the source after the last exported watermark are not in any file. The restore does not
know them. How often to export, and so how much can be lost, is an owner decision.

`DocumentDispositionExportReplayPostgreSqlTests` runs this path on PostgreSQL: it exports a source
database, restores a file-level copy taken before the purges, replays the file and compares the
surviving audit records, holds and history with the source.

### External prerequisites

The history makes suppression possible. Production suppression also depends on these deployment
decisions, which stay open until the hosting platform is chosen:

| Prerequisite | Open decision |
| --- | --- |
| Authoritative copy | Where the exported history files live outside the backup they must correct, how often a watermark is recorded and an export taken, who does it, how long files are kept, and which secret store holds the signing key |
| Audit trail copy | Where document audit records and data-subject request audit records are copied continuously outside the backup, who checks that the copy is complete, how it is read or brought back after a restore, and which retention it follows |
| Operator surface | The application operations and the Management Web page exist; see [Operator surface](#operator-surface). Open: the scheduled job that calls them and stores the file |
| Backup and WAL expiry | Backup frequency, retention of base backups and WAL, and how expired records leave backups |
| Encryption and recovery access | Backup encryption, key custody and rotation, and who may restore or read a backup |
| Copy owners | Owners and deletion latency targets for the copies in [Copies](#copies), and everything about copies the deployment adds (replicas, log stores, backups) |
| Rehearsal | A protected restore rehearsal on the chosen configuration, with recorded results |

## Default decisions for owner review

The owner asked for sensible defaults instead of open questions. Each decision below keeps the
implemented behavior and is marked for the owner's review. Counsel's review of jurisdiction-specific
exceptions and finalized retention is still open, so this policy makes no legal claim about them.

| Decision | Default | Status |
| --- | --- | --- |
| Finalized, superseded and voided revisions | Retained indefinitely. No expiry, no deletion endpoint, and the draft purge never selects a finalized revision. | Owner review pending |
| Draft, audit and idempotency purges | The periods and purge rules in [Retention rules](#retention-rules) stay unchanged, and every purge checks holds first. | Owner review pending |
| Regeneration | Regeneration compares the recorded source and template versions with the current ones before it creates a revision. A changed source or template requires staff to acknowledge the changes before approval. An older finalized revision becomes superseded only when the newer revision is finalized. | Owner review pending |
| Hold release authority | Follows the staff directory: with one active staff member the sole Admin releases alone, with the full audit trail; with two or more a different active member approves. See [Release follows the company's staffing](#release-follows-the-companys-staffing). | Owner review pending |
| Jurisdiction-specific exceptions | None applied. Counsel decides them as part of the retention policy approval. | `Pending legal review` |
| Disposition history retention | Kept indefinitely, like purge evidence, until backup and WAL expiry is approved. Entries hold opaque identifiers and codes only. | Owner review pending |
| Watermark settling period | 15 minutes. A watermark can claim completeness only up to 15 minutes before it is recorded. | Owner review pending |
| Replay authority | The Admin runs the replay on the restored database before maintenance resumes. With two or more active staff members, a different active member reviews the replay report before maintenance resumes. | Owner review pending |
| Replay refusal | A missing or uncovering watermark, a late snapshot, an unknown restored entry or a contradiction refuses the whole replay and changes nothing. So does a file that fails its format, count, hash or entry checks, and a file older than the watermark the database holds. | Owner review pending |
| Replay permission | A separate permission, `operations.disposition-history`, held by the `Admin` role only. It covers the watermark, the export and the replay. | Owner review pending |
| Export file | Versioned JSON with an entry count, a content hash and an HMAC-SHA-256 tag under a deployment-held key, at most 10,000 entries and 8 MiB. No unsigned mode. | Owner review pending |

## Copies

Replicas, indexes, caches, exports, processor copies and backups follow the same periods. The
generic [backup and restore guidance](production-readiness.md#backup-restore-and-disaster-recovery)
applies. A restored Admin database is corrected by the [restore suppression](#restore-suppression)
replay. Document-specific backup rotation and selective deletion from backups don't exist yet.
Deletion is not complete until every covered store and copy has the approved outcome.

### Copies the application owns

This table covers Admin document, customer and data-subject data. It lists what the application's own
code keeps outside the primary rows.

| Copy | What it holds | How a deletion reaches it | How to verify |
| --- | --- | --- | --- |
| Redis cache | Nothing from Admin. The Admin API and its workers get no cache. Public Web and the Catalog API keep visitor rate-limit counters there (`vt:rate-limit:` keys). Management Web registers the output cache, and no page or endpoint opts in. Every Admin route group answers `no-store` | Nothing to delete | List the keys of the cache: only `vt:rate-limit:` keys appear. Search `src/ViajantesTurismo.Management.Web` for `CacheOutput`: no match |
| Subject-access exports | No stored export. The export is built for each request and returned in the response. The case keeps a delivery count and the last delivery time; the history and the subject-request audit keep one record of the delivery with identifiers only. Management Web shows the export on screen and holds it in the memory of that browser session | The erasure anonymizes the profile, so a later export shows the anonymized values. A copy that staff saved or sent is outside the application | Deliver an export after the erasure and read it. Ask staff about copies they sent |
| Read models | No second store. The read context reads the same Admin tables. The Catalog database receives tour identifiers and names only; the Admin outbox and the Catalog transport carry tour and Branding events only | The delete or anonymization of the row is the delete of the read model, in the same transaction | Read the record through the Admin API after the deletion |
| Indexes | PostgreSQL indexes on the same tables, for example the unique index on the customer email. No search engine and no full-text index | PostgreSQL updates the index in the transaction that changes the row. The old row version and its index entry stay on disk until vacuum reclaims them | Query by the old value: no row. For disk reclamation, read the vacuum statistics of the table |
| Sealed artifacts | `DocumentArtifactBodies` in the Admin database. No object storage holds Admin data | Finalized artifacts have no deletion today; see [Retention rules](#retention-rules) | Not applicable until a deletion workflow exists |
| Purge evidence | Counts and times only, no record identifier | Nothing to delete | Read `DocumentRetentionPurgeRecord` and `DocumentAuditPurgeRecord` rows |
| Disposition history and its exports | The identifiers of removed records and of erased customers, kept indefinitely. Each exported file is a further copy outside the database | Not deleted: the history is what keeps a deletion in force after a restore | Count the files in the deployment's storage against the export schedule |
| Logs and traces | No personal data or document content by rule; see [Privacy classification](../privacy-classification.md) | Log retention of the deployment | Search the log store for a known customer email |

**Owner decisions, still open:**

- **Latency targets.** No target exists for how long after a purge or an erasure each copy above must
  be clean. In the application the copies in the same database are clean when the transaction commits.
- **Backup rotation.** Backup frequency, retention of base backups and WAL, encryption, access, and how
  expired records leave backups. Until a backup expires it still holds the removed record, and only
  the replay keeps it from coming back.
- **Retention of export files and of the history.** Both hold the customer identifier of an erasure.
- **Copies the deployment adds.** Database replicas, log and trace stores, and monitoring exports are
  not application code. Their owners, latency and verification belong to the deployment.

## Follow-up work

Each gap above is tracked as an issue instead of a placeholder in this policy:

- Document-specific backup rotation, where the exported history files are kept and on which schedule,
  the audit trail copy and latency targets for the copies.
- Finalized-artifact retention.

## Implementation evidence and references

- Draft limits: `src/ViajantesTurismo.Admin.Domain/Documents/DocumentLimits.cs`.
- Audit limits: `src/ViajantesTurismo.Admin.Domain/Documents/DocumentAuditLimits.cs`.
- Supersede lineage and finalized retention tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Documents/TravelDocumentFinalizationTests.cs`.
- Hold, purge and release tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Documents/Holds/`.
- Disposition history and replay tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Documents/DocumentRestoreReplayPlanTests.cs` and
  `tests/ViajantesTurismo.AppHost.Tests/Admin/Infrastructure/Documents/DocumentDispositionReplayPostgreSqlTests.cs`.
- Export file and operator surface tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Documents/DocumentDispositionHistoryExportTests.cs`,
  `tests/ViajantesTurismo.Admin.Api.Tests.Api/Operations/DispositionHistoryEndpointTests.cs` and
  `tests/ViajantesTurismo.AppHost.Tests/Admin/Infrastructure/Documents/DocumentDispositionExportReplayPostgreSqlTests.cs`.
- Regeneration review tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Documents/TravelDocumentManualReviewTests.cs`.
- [Generated travel documents](../generated-travel-documents.md).
- [Generated document workflow ADR](../adr/20260710-generated-travel-document-format-and-workflow.md).
- [Privacy classification and redaction](../privacy-classification.md).
- [Production readiness and backup guidance](production-readiness.md#backup-restore-and-disaster-recovery).
- [GDPR Articles 5 and 17](https://eur-lex.europa.eu/eli/reg/2016/679/oj/eng).
- [Brazil LGPD Articles 15 and 16](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709.htm).
