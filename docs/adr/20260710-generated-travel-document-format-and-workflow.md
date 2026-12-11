# ADR-036: Generated Travel Document Format and Workflow

**Status**: Accepted — 2026-07-10

## Context

ViajantesTurismo needs generated travel documents for customer-facing and internal staff workflows.
The documents combine booking, customer, tour, pricing, payment-state, and operational data. That data
can contain personal data and sometimes sensitive personal data, so generation must preserve source
ownership, authorization, audit, retention, and privacy boundaries.

Staff also need to review and correct customer-facing text before a document becomes final. The final
customer artifact should be an accessible PDF, but a PDF is not a safe editing or canonical state
format.

The first implementation should be a small vertical slice. It should not choose a broad rendering
framework, workflow engine, or storage abstraction before one document path proves the behavior.

## Decision

Use a structured, versioned document draft as the editable intermediate format. Generate PDFs only
from approved drafts. Treat finalized PDFs as immutable derived artifacts.

- Drafts store source references and version or hash signals; booking, customer, tour, pricing, and payment
  data stay owned by their sources. Staff edits change only document-specific fields, and a source correction
  happens in its owner first, followed by regeneration.
- The draft is structured data with stable field identifiers, template identifier and version, field
  editability, and privacy classification. It is not arbitrary HTML, Markdown, DOCX, or PDF.
- Document revisions move through explicit states: `DraftGenerated`, `InReview`, `ChangesRequested`, `Approved`,
  `Finalized`, `Superseded`, and `Voided`. Finalization requires an approved draft, and a correction creates a new
  revision instead of editing a finalized artifact.
- The renderer is chosen by the first implementation slice. It must produce accessible, selectable-text output
  that is deterministic for the same finalized draft, template version, and renderer version.

The draft fields, accessibility requirements, storage, audit, retention, and privacy rules are maintained in the
[generated travel document specification](../generated-travel-documents.md).

## Consequences

### Positive

- Staff can review and edit safe document fields before finalization.
- PDFs remain stable customer artifacts instead of mutable source state.
- Source ownership stays with existing booking, customer, tour, pricing, and payment boundaries.
- Regeneration can compare recorded source signals with current source data.
- Audit and telemetry can prove actions without leaking document contents.
- The first vertical slice can validate renderer, storage, review, and privacy behavior before more
  document types are added.

### Negative

- A draft schema and migration path are required before the first PDF renderer is useful.
- Manual overrides need conflict handling when source data or templates change.
- Accessibility requirements constrain renderer choice and may require more testing than a simple
  print-to-PDF path.
- Finalized immutable artifacts require explicit supersede/void workflows for corrections.

## Alternatives Considered

### Edit the PDF directly

Rejected. PDF editing makes validation, privacy classification, review-state enforcement, and
regeneration conflict detection harder.

### Store arbitrary HTML or Markdown as the canonical draft

Rejected for the first slice. Arbitrary markup increases sanitizer, accessibility, styling, and data
leakage risks before there is a proven need for rich free-form content.

### Generate final PDFs directly from source data with no review draft

Rejected. Staff need a manual review/finalization step, and finalized documents must show which source
signals and template version were reviewed.

### Adopt a workflow engine or rendering framework now

Rejected. The current need is one vertical slice. Choose the smallest renderer and state transitions
that satisfy tests and accessibility requirements; revisit broader tooling after at least two document
types prove shared needs.

## Links

- [ADR Index](../ARCHITECTURE_DECISIONS.md)
- [Generated travel documents](../generated-travel-documents.md)
- [Document retention and legal-hold policy proposal](../operations/document-retention-and-legal-hold.md)
- [Privacy classification and redaction](../privacy-classification.md)
