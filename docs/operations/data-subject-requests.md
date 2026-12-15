# Data-subject requests

| Attribute | Value |
| --- | --- |
| Status | Pending legal review |
| Policy identifier and version | `DSR-1.0` |
| Supersedes | None |
| Superseded by | None |
| Owner | Product |
| Retention values | The technical defaults of [`DOC-RET-1.0`](document-retention-and-legal-hold.md) |

> This page describes how the application handles a data-subject request. It is not legal advice and
> makes no claim that the workflow satisfies GDPR, LGPD or any other law. Counsel has not approved the
> purposes, deadlines, exceptions or subject linkage below. Each decision is a default the owner asked
> for and is marked for review.

The request itself, the requester's correspondence, the identity evidence and any counsel analysis stay
in an access-controlled case record outside this application. The application records an opaque
reference to that record, the decisions, the actors and the counts of what changed.

## Workflow

Management Web lists cases at **Subject requests** (`/privacy/subject-requests`). The Admin API serves
the same workflow under `/api/v1/privacy/subject-requests`.

1. **Open.** An Admin opens a case with the kind (`Access` or `Erasure`), the Admin customer ID of the
   subject, an opaque case reference and the date the request arrived. An unknown customer is
   `404 Not Found`. The caller chooses the case ID. A second request with the same ID is `409 Conflict`
   with the problem code `already_created` and opens no second case. When the values on the page differ
   from the stored case, the page says that the latest changes are not saved and links to that case.
2. **Verify identity.** An Admin records the method (`KnownContactChannel`, `IdentityDocumentSighted`
   or `RepresentativeAuthority`) and an opaque reference to the evidence. Nothing is exported or erased
   before the identity is verified.
3. **Fulfil or reject.**
    - An access case delivers the export: the customer profile, the bookings that name the subject and
      the generated document revisions linked to them, with document metadata only. Finalized artifacts
      stay behind their own audited download. Every delivery is audited, and the case completes on the
      first one. The page shows every exported value and saves the same data as a JSON file. See
      [Customer and booking records](#customer-and-booking-records) for what is withheld.
    - An erasure case is requested, then approved under the staffing rule below, then carried out or
      refused in the same transaction as the approval. Before it sends a request or an approval, the page
      names the customer and asks for confirmation.
    - Any open case can be rejected with an opaque reason code, for example when the identity cannot be
      verified.

Statuses: `AwaitingVerification`, `Verified`, `AwaitingErasureApproval`, `Completed`, `Refused` and
`Rejected`. `Completed`, `Refused` and `Rejected` are final; a completed access case still accepts a
repeated, audited delivery.

## Authorization and staffing

- Every route requires the `privacy.subject-request` permission. Only the `Admin` role holds it;
  `Operator`, `Reader` and `OperationsScheduleController` do not. The actor is always the authenticated
  subject, never a value from the request body.
- **Register only Admins as staff.** The directory cannot see roles, and every active member counts. An `Operator` or
  `Reader` registered as staff turns on the two-person control with nobody able to satisfy it. The **Staff** page warns
  about this above the registration form. Deactivate that member and every pending erasure then completes with the
  remaining staffing. The initial member is registered when an Admin opens the **Staff** page or makes the first
  decision that reads the count, not at sign-in. A sole Admin can request and approve alone, and can deactivate any
  member except the last. The control looks only at the staff active now, so a case waiting in `AwaitingErasureApproval`
  needs no second person once one member is active. An Admin can therefore bypass the control by deactivating the other
  member. The deactivation is audited in the staff directory audit, and the owner accepts the bypass because the company
  runs with one Admin.
- **One active staff member:** the sole Admin requests and approves an erasure alone. The case records
  the requester, the approver and the active staff count of one.
- **Two or more active staff members:** the erasure waits in `AwaitingErasureApproval`. A different
  active member of the [staff directory](production-readiness.md#provision-one-human-admin) approves
  it. The requester's own approval, and an approval by a deactivated member, is `409 Conflict` and
  changes nothing.
- **Two decisions at the same time:** every change raises the version of the case, so only the first is
  stored. The other is `409 Conflict` with the problem code `concurrency_conflict` and changes nothing.
  Read the case, then decide again.

## Erasure rules

- **Subject linkage.** A subject is an Admin customer. Its documents are:
    - the revisions of every booking that names the customer as the principal traveller or the companion;
    - the revisions that recorded the customer as a traveller when they were generated. Each booking
      document revision stores the customer IDs of the principal traveller and the companion at
      generation (`TravelDocumentRevisions.TravelerCustomerIds`), so a traveller who later leaves the booking
      still reaches the revisions generated while they were on it. A revision generated after they left
      is not linked to them.

  Tour-scoped documents that have no booking name no subject, record no traveller and are not reached.
- **Disposition holds.** The erasure checks every linked document lineage for a hold once, inside the
  approval transaction. If any lineage is held, nothing is erased and the case closes as `Refused`
  with reason `DispositionHold`. A new case can be opened after the hold is released. If hold state
  cannot be determined, the request fails and nothing changes.
- **Unfinalized drafts** of the linked lineages are deleted, and lineages left empty are removed. A
  draft can be regenerated from its booking, so deleting it also removes the companion's copy of the
  same draft.
  Each deleted revision adds a `DraftRevisionErased` entry to the document disposition history, so a
  [restore replay](document-retention-and-legal-hold.md#restore-suppression) removes it again. The
  anonymization adds a `CustomerAnonymized` entry and every booking that names the subject adds a
  `BookingStaffTextErased` entry, so the replay also anonymizes the profile and clears the staff text
  again. The entries hold identifiers and a reason code only. The replay also restores the case; see
  [Restore](#restore).
- **Finalized, superseded and voided revisions** are a retention exception. They are kept under
  `DOC-RET-1.0` and counted in the outcome.
- **Document audit records** are metadata only and follow their 24-month retention.
- **Active bookings.** A pending or confirmed booking that names the subject still needs the data for the
  trip. It refuses the erasure, after the hold check, and the case closes as `Refused` with reason
  `ActiveBooking`. Staff cancel or complete the booking first and open a new case. A booking the subject
  has left no longer names them, so it does not refuse the erasure: the drafts generated while they were
  on it are deleted, and staff regenerate the draft for the remaining traveller.
- **Traveller changes under a hold.** Adding, replacing or removing the companion of a booking is
  `409 Conflict` while a disposition hold restrains any document lineage of that booking. Other booking
  edits stay allowed. Release the hold first. If hold state cannot be determined, the edit fails and
  nothing changes.

## Customer and booking records

The inventory below lists every record class a subject request reaches, its owner and what each right does to it.

| Record class | Owner | Access export | Erasure |
| --- | --- | --- | --- |
| Customer profile: names, birth date, nationality, occupation, identification, contact, address, measurements, preferences and health data | Admin customers | Included | Irreversibly anonymized: every identifying value is replaced by the `Anonymized` placeholder, the e-mail becomes a unique address in the reserved `.invalid` domain, health data is cleared and `Customers.AnonymizedAt` is set. Only the country and the bike, room and bed choices are kept. An anonymized customer cannot be revised or booked again, and the customer list and the booking choices leave them out. |
| Emergency contact | Admin customers | Withheld: it identifies another person | Anonymized with the profile |
| Companion link on the profile | Admin customers | Withheld: it identifies another customer | Cleared |
| Booking: status, role, prices and the other traveller | Admin tours | Booking ID, status and the subject's role only; the other traveller is withheld | Kept; it holds no personal value besides the customer IDs |
| Booking notes and discount reason | Admin tours | Withheld: staff free text can name other people | Cleared; the discount type and amount are kept |
| Payment and financial records, payment instructions and their audits | Admin payments | Flagged as restricted; details go through the restricted case record | Restricted: kept unchanged as a retention exception and counted in the outcome |
| Generated documents | Admin documents | Metadata of each revision | Drafts deleted; finalized revisions kept |
| Derived copies: backups, replicas, exports and processor copies | Operations | Not included | Not reached; see [Copies](document-retention-and-legal-hold.md#copies) |

The outcome of a completed erasure is the deletion and suppression receipt the application records:
whether the customer was anonymized, and the counts of deleted drafts, cleared booking notes, kept
finalized revisions and restricted financial records. Downstream copies need their own receipts.

## Audit evidence

Each change adds one row to `privacy.subject_request_audit` in the same transaction as the change: the
case ID, action, resulting status, actor, the active staff count of an erasure decision, the
verification method, the refusal reason and the erased and retained counts. The audit never holds the
case reference, the evidence reference, a reason code, the customer ID or any field value. Logs and
traces carry no case data.

## Restore

Every change to a case also adds one entry to the document disposition history in the same transaction:
opened, identity verified, export delivered, erasure requested, erasure completed, erasure refused and
rejected. An entry holds the case ID, the subject's customer ID, the kind, the actor, the time and, where
the change has one, the verification method, the active staff count, the refusal reason or the rejection
reason code. It never holds the case reference, the evidence reference, the date the request arrived or
the outcome counts.

A [restore replay](document-retention-and-legal-hold.md#replay-after-a-restore) brings each case to its
recorded status, so a restored database does not show an erasure as never requested, approved or
refused. It also erases the data again. What the history leaves out does not come back:

- A case opened after the backup point shows the placeholder reference `restored:<case ID>` and its
  opening time as the date the request arrived.
- A restored verification has no evidence reference, and a restored completed erasure has no outcome
  counts.
- The audit rows written after the backup point are lost. They need a copy outside the backup; see
  [External prerequisites](document-retention-and-legal-hold.md#external-prerequisites).

Find the restricted case record by the case ID and keep the receipt there.

## Default decisions for owner review

| Decision | Default | Status |
| --- | --- | --- |
| Who handles requests | Admin only, through the new `privacy.subject-request` permission. | Owner review pending |
| Identity verification | Three bounded methods and an opaque evidence reference; no evidence copy in the application, its audit or its logs. | Owner review pending |
| Retention values | Today's technical values of `DOC-RET-1.0`: drafts 30 days, audit records 24 months, finalized revisions indefinitely. | `Pending legal review` |
| Holds and finalized artifacts | A hold on any linked lineage refuses the erasure; finalized revisions are kept as a retention exception. | `Pending legal review` |
| Erasure approval | Staffing-aware: alone with one active member, a different active member with two or more. | Owner review pending |
| Subject linkage | The Admin customer ID, through the bookings that name it. | `Pending legal review` |
| Customer data | Anonymized rather than deleted, so bookings, payments and documents keep a valid reference. | Owner review pending |
| Payment and financial records | Restricted rather than erased; current behaviour is kept. | `Pending legal review` |
| Active bookings | A pending or confirmed booking refuses the erasure. | Owner review pending |
| Other people's data in an export | Emergency contact, companion, the other traveller and booking notes are withheld. | `Pending legal review` |
| Deadlines and extensions | Not tracked by the application; the restricted case record owns them. | `Pending legal review` |

## Not done

- Correction requests, which go through the ordinary customer edit.
- Erasure from backups, replicas and processor copies; see [Copies](document-retention-and-legal-hold.md#copies).
- Deadlines, reminders and jurisdiction-specific exceptions.

## Implementation evidence

- Domain rules: `src/ViajantesTurismo.Admin.Domain/Privacy/` and `Customer.Anonymize`.
- Handlers: `src/ViajantesTurismo.Admin.Application/Privacy/`.
- Tests: `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Domain/Privacy/`,
  `tests/ViajantesTurismo.Admin.Application.Tests.Unit/Application/Privacy/` and
  `tests/ViajantesTurismo.Admin.Api.Tests.Api/Privacy/`.
- [Privacy classification and redaction](../privacy-classification.md).
- [EU guidance on requests from individuals][eu-requests].
- [Brazil LGPD, Articles 18 and 19](https://www.planalto.gov.br/ccivil_03/_ato2015-2018/2018/lei/l13709compilado.htm).

[eu-requests]: https://commission.europa.eu/law/law-topic/data-protection/information-business-and-organisations/dealing-requests-individuals_en
