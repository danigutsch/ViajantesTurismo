# ADR-041: Catalog Media Metadata and Object Ownership

**Status**: Accepted ownership decision — 2026-10-20. Provider convergence and deletion hardening
remain implementation work; this ADR does not claim they already pass conformance tests.
Owner: Catalog maintainers.

## Context

Catalog keeps editorial/publication metadata in its database and binary originals/variants in local
or S3-compatible storage. Object headers duplicate some database fields, but the local adapter does
not round-trip all S3 metadata. A database transaction cannot atomically commit object-store writes.
We need one repair authority without making a storage listing a public-content catalogue.

## Decision

Catalog's database is canonical for identity, editorial meaning, relationships, lifecycle, and public
eligibility. Object storage is canonical for bytes that actually exist and provider transport state.
Object metadata is advisory to application decisions and never grants publication or access.

- Never repair business metadata from a storage header, and never mutate bytes under a referenced
  key to make metadata agree.
- Originals are private processing inputs. Public delivery serves only approved, sanitized variants.
- Each accepted original or variant identity is immutable: new content gets a new opaque key and a
  new reviewed reference. A different payload for an existing key is a conflict.
- Write bytes before committing the ready or reference state, and compensate on database failure.
- Deletion needs explicit owned intent and a fresh check of every reference and in-flight operation;
  an inventory scan alone never approves a delete. Accepting this ADR authorized no deletion.
- Local and S3-compatible providers must behave the same where the application observes them, and
  must report a missing capability instead of synthesizing evidence for it.

The field ownership table, failure repair table, provider conformance list and migration sequence
are maintained in [Cloud media object storage](../media-cloud-storage.md#media-metadata-and-object-ownership).

## Consequences

Editorial review and publication cannot be bypassed by manipulating object headers. Provider swaps
have a concrete contract and repair direction. Byte/metadata duplication is small and intentional.
The database is still not a backup of original bytes, and cross-store operations require compensation,
monitoring, and recovery. Existing overwrite/deletion-race gaps remain visible instead of being
hidden by an ownership document.

## Alternatives

- Object storage as the metadata catalogue: rejected because listings cannot express governed
  relationships, review history, public eligibility, and transactional editorial updates.
- Duplicate all editorial fields into object metadata: rejected because it creates conflicting
  authorities, privacy exposure, and provider-specific update behavior.
- Store all media bytes in the database: not selected; it changes backup/scaling behavior without
  a demonstrated need and does not remove the need for safe public delivery.

## Links

- [ADR index](../ARCHITECTURE_DECISIONS.md)
- [Cloud media object storage](../media-cloud-storage.md#media-metadata-and-object-ownership)
- [Catalog bounded context](../bounded-contexts/Catalog.md)
- [Multi-store consistency audit](../architecture/multi-store-consistency-audit.md)
- [Privacy classification](../privacy-classification.md)
- [Amazon S3 metadata semantics](https://docs.aws.amazon.com/AmazonS3/latest/userguide/UsingMetadata.html)
- [Amazon S3 ETag semantics](https://docs.aws.amazon.com/AmazonS3/latest/API/API_Object.html)
