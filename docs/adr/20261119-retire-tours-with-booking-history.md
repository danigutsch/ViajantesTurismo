# ADR-047: Tour retirement with retained booking history

## Status

Accepted, 2026-11-19. The Admin API owner approved the retirement semantics, role grant and
Catalog completion contract. The existing retention and hold policy applies to retained records.

## Context

Admin needed a way to remove a tour from sale. A physical delete of the Tour row would cascade to
its bookings, which payment history and snapshots restrict and which document lineages, revisions
and audit records still reference without a foreign key. Catalog owns publication of the tour in
a separate database, so an Admin-only change would leave the public page visible.
[PostgreSQL foreign key actions](https://www.postgresql.org/docs/18/ddl-constraints.html#DDL-CONSTRAINTS-FK)

## Decision

`DELETE /api/v1/tours/{id:guid}` retires the tour. HTTP DELETE allows the server to archive the
underlying data instead of removing it.
[HTTP DELETE semantics](https://www.rfc-editor.org/rfc/rfc9110.html#section-9.3.5)

- Retirement stores a marker on the original row and keeps its identifier, bookings, payments,
  documents, audit records and holds. It performs no retention disposition.
- A pending or confirmed booking blocks retirement with a conflict; the operation never cancels
  bookings automatically. Cancelled and completed bookings do not block it.
- Retirement and new bookings serialize on the Tour row lock, and retirement commits its marker,
  audit record and outbox event together.
- Catalog withdraws the public tour behind a durable fence and reports completion back to Admin.
  The endpoint returns `202 Accepted` until that completion arrives and `204 No Content` after.
- Retirement has its own `tour.delete` permission, granted to the Admin role.

The responses, locking order, replay behavior, Catalog fence and rollout steps are maintained in
[Admin tour retirement](../bounded-contexts/Admin.md#tour-retirement).

## Consequences

- Admin needs a historical read path for retired tours next to the active-tour queries.
- Two durable cross-context events, `admin.tour.retired` and `catalog.tour.retirement-applied`,
  must stay compatible, and the Catalog fence cannot be dropped once a retirement has committed.
- Catalog and Public Web tour reads give up response caching so that the fence takes effect at once.
- Proof needs real PostgreSQL concurrency between booking creation and retirement, replay after
  commit, and reordered or duplicated Catalog deliveries.

## Alternatives

- **Physical deletion.** Rejected: it needs a governed purge, a full dependency inventory, safe
  handling of historical references and holds, and a Catalog withdrawal protocol anyway. The
  existing cascade and restrict constraints make it a retention operation, not a sales one.
- **Admin-only retirement.** Rejected: Catalog would keep publishing a tour that Admin considers
  retired.
- **Cancel active bookings automatically.** Rejected: staff resolve each pending or confirmed
  booking themselves before the tour can retire.

## Links

- [Architecture decision index](../ARCHITECTURE_DECISIONS.md)
- [Admin tour retirement](../bounded-contexts/Admin.md#tour-retirement)
- [Asynchronous contracts](../ASYNC_CONTRACTS.md)
- [Bounded context databases and outbox ownership](20260705-bounded-context-databases-and-outbox-ownership.md)
- [Document retention and legal hold](../operations/document-retention-and-legal-hold.md)
