# Cloud media object storage

Cloud media storage uses AWS S3 as the first provider. The S3-compatible adapter is the SharedKernel
package `PandaBear.SharedKernel.ObjectStorage.S3`, which implements the host-agnostic
`PandaBear.SharedKernel.ObjectStorage` contract (`IObjectStore`). It supports application-owned object
keys, object metadata, inventory, reads, writes and deletion. Catalog keeps the key policy
(`CatalogDomainLimits.MaxMediaObjectKeyLength`), reconciliation and publishing rules, and binds the
`Catalog:MediaObjectStorage` sections to the package options. SeaweedFS remains available for local development.

Garage v2.4.1 was rejected on 2026-10-21: the current adapter's upload fails with
`Bad request: Invalid payload signature`. The rejected-provider evaluation tests were removed when
hosted tests were consolidated; SeaweedFS remains covered by real storage integration tests. Its
[AGPL-3.0 license](https://github.com/deuxfleurs-org/garage/blob/main-v2/LICENSE)
and [S3 policy/versioning gaps](https://garagehq.deuxfleurs.fr/documentation/reference-manual/s3-compatibility/)
also require review before reconsideration.

## Storage and scanning responsibilities

| Flow | SharedKernel dependency | Application responsibility |
| --- | --- | --- |
| Upload body | `IO` supplies a bounded, seekable lease for streams that need several passes. | Catalog chooses upload bounds, accepted media types, scan ordering, and cleanup on failure. |
| Scan and health | `MalwareScanning` supplies the scan contract. `MalwareScanning.ClamAv` implements the clamd protocol, options, and health probe. | Catalog maps scanner results to media decisions through `MalwareScannerMediaUploadScanner` and keeps the upload and publication policy. |
| Object operations | `ObjectStorage` defines keys, metadata and stream operations. `ObjectStorage.S3` implements S3 authentication, transport and telemetry. | Catalog generates object keys, owns gallery metadata and associations, and controls variants, publication and reconciliation. |
| Local service topology | `Aspire.Hosting.ClamAv` and `Aspire.Hosting.SeaweedFs` configure the local service resources. | AppHost selects local or external infrastructure and supplies endpoints and credentials through configuration. |

The Catalog application consumes the stream and object contracts. Catalog infrastructure owns the concrete S3 and ClamAV
registrations. The Aspire hosting packages are used by AppHost. The same Catalog workflow and compatibility checks apply
when the deployment binds an external provider to those registrations.

## Configuration

Configure `Catalog:MediaObjectStorage:S3` on every Catalog API and worker that accesses media:

```json
{
  "Catalog": {
    "MediaObjectStorage": {
      "S3": {
        "Endpoint": "https://s3.eu-central-1.amazonaws.com",
        "AuthenticationRegion": "eu-central-1",
        "ForcePathStyle": true,
        "Bucket": "example-catalog-media",
        "AutoProvisionBucket": false,
        "PublicBaseUri": "https://media.example.com/"
      }
    }
  }
}
```

Supply `AccessKey` and `SecretKey` through the deployment secret store, never committed
configuration. The S3 section takes precedence over the existing `SeaweedFs` section.
Pre-provision the private bucket. Grant the application only bucket-prefix listing and object
read/write/delete rights; it needs no bucket-creation permission. Keep public access blocked
and expose published objects through a restricted CDN origin. `PublicBaseUri` is independent
of the authenticated storage endpoint and preserves escaped object-key segments.

## Direct upload tickets

The adapter supports presigned PUT URLs with a positive lifetime of at most seven days.
Tickets bind the application-owned object key and sign both `Content-Type` and exact
`Content-Length`; clients must send the returned required headers. Short lifetimes are
preferred. Expiration can occur sooner when underlying credentials expire. No credentials
are returned to the client. Signed URLs are credentials and must not be logged.

This capability does not introduce a public upload endpoint or bypass the existing server
upload validation, malware scanning, decoding, accessibility review or publication workflow.
A future direct-upload flow must stage objects privately and run those checks before making
objects publishable. Browser clients cannot set `Content-Length` manually; their HTTP stack
must send the known body length. Configure narrowly scoped bucket CORS only if enabling that
flow. Presigned PUT does not offer a size range policy; this adapter signs the exact length.

## Telemetry

The adapter emits `object_storage.*` activities from the `SharedKernel.ObjectStorage.S3` activity source, tagged with the
operation name only. Bucket, object key, URL and request identifiers are never tagged, and HttpClient
instrumentation is suppressed while an operation runs, so path-style URLs cannot reach trace exporters.
AWS SDK metrics stay registered.

## SeaweedFS transport and workload identity

Use TLS for the S3 endpoint and for the gateway's connections to the OIDC issuer and its JWKS endpoint.
Issue the S3 leaf certificate from the platform's dedicated storage CA with the S3 service DNS name
in the subject alternative names. The platform manages the CA private key and rotation. The SeaweedFS
workload receives the leaf certificate and its private key through read-only secret mounts. Catalog
receives the public CA bundle in its trust store and verifies the certificate chain and DNS name.
SeaweedFS receives the public CA bundle for the issuer separately through the OIDC provider's
`tlsCaCert` setting when the issuer uses private trust. Roll the CA bundle out to verifying clients
before rotating the leaf to that CA. Rotate the leaf and key together. Check the new trust chain with
fresh connections before removing the previous CA.

The pinned 4.39 gateway reads the minimum protocol from `security.toml`, for example
`min_version = "TLS 1.2"` in `[tls]`. The evaluation runs `weed mini` with `-s3.cert.file` and
`-s3.key.file` pointing at the secret mounts. Standalone `weed s3` uses `-cert.file` and `-key.file`.
With this version, supplying the certificate and key on the normal S3 port and leaving the
separate HTTPS port unset serves HTTPS on the normal port. Configuring a separate HTTPS port
retains the HTTP listener. Publish only the verified S3 endpoint. Keep the SeaweedFS filer,
master, admin and volume interfaces private.
[Pinned S3 listener][seaweed-s3-source] · [SeaweedFS security configuration][seaweed-security]

Register a dedicated workload client with the application identity provider. The issuer must be the
exact HTTPS realm URL and the configured JWKS URI must be the issuer's HTTPS signing-key endpoint.
Give the S3 workload a distinct audience and client ID, such as `catalog-media-storage`. Limit the
accepted issuer and audience in the OIDC provider in `-s3.iam.config`, or `-iam.config` for standalone
`weed s3`. Require a trusted workload claim in the SeaweedFS role trust policy. The evaluation uses
the `roles` claim `catalog-media-writer` from a dedicated Keycloak service account, an exact issuer
condition and the configured federated provider. The deployment must bind that claim to the
authorized Catalog workloads. Ordinary user tokens and application login clients must have no
storage role.

Use `AssumeRoleWithWebIdentity` over HTTPS to exchange the workload token for an access key,
secret key, session token and expiration. Pass all three credential values to the S3 SDK for SigV4
signing. Request a 15-minute session and renew before the returned expiration. The test grants
`GetObject`, `PutObject`, and `DeleteObject` on its dedicated bucket's `catalog/` prefix. For the
application, scope these actions to its actual Catalog key prefixes and grant `ListBucket` only for
the prefixes the inventory and reconciliation jobs read. Pre-provision the bucket with a separate
infrastructure identity. Store any justified static credentials for non-OIDC infrastructure in the
deployment secret store and rotate them independently. The STS signing key is a separate server
secret. Never log workload tokens, STS credentials or presigned URLs. [SeaweedFS OIDC][seaweed-oidc] ·
[STS API][aws-sts]

The default Aspire development stack keeps the bundled SeaweedFS on private endpoints with generated
development-only credentials. Use the hosted test to exercise verified TLS locally without a
machine-wide trust change. It generates a disposable test CA and separate leaf certificates for
Keycloak and SeaweedFS. The test client trusts only that CA in its own certificate chain policy.
The disposable CA has no revocation service. In deployments, use the platform's certificate
revocation policy.
For an external development service or a cross-host deployment, use HTTPS and install the appropriate
public CA bundle. Supply certificates with the real service host names.

Run the evaluation with the pinned containers and the repository's .NET S3 SDK.

```bash
dotnet test --project tests/ViajantesTurismo.HostedTests -- --filter-class '*SeaweedFsWebIdentityTests'
```

The application adapter currently uses configured credentials. Enabling workload identity in a
deployment requires an approved credential provider that acquires and refreshes SeaweedFS sessions
for the adapter, the deployment's issuer and CA configuration, and a staging check from the actual
Catalog API and worker identities.

### ClamAV boundary

`clamd` has no OIDC authentication and its native TCP transport is unauthenticated and unencrypted.
Keep it on a private Aspire endpoint and restrict production ingress to designated scanning
callers. For cross-host traffic, terminate mutually authenticated TLS at a platform proxy or sidecar
and keep the plaintext hop local to the scanner. Apply platform network policy at both ends.
[ClamAV daemon documentation][clamav-scanning]

[seaweed-s3-source]: https://raw.githubusercontent.com/seaweedfs/seaweedfs/db42bb49757b459551607939807017d7a9d5a94a/weed/command/s3.go
[seaweed-security]: https://github.com/seaweedfs/seaweedfs/wiki/Security-Configuration
[seaweed-oidc]: https://github.com/seaweedfs/seaweedfs/wiki/OIDC-Integration
[aws-sts]: https://docs.aws.amazon.com/STS/latest/APIReference/API_AssumeRoleWithWebIdentity.html
[clamav-scanning]: https://docs.clamav.net/manual/Usage/Scanning.html

## Media metadata and object ownership

[ADR-041](adr/20261020-catalog-media-metadata-and-object-ownership.md) makes the Catalog database canonical for
media meaning and the object store canonical for bytes. This section holds the field-level rules, failure repair,
and conformance work that follow from it. Provider convergence and deletion hardening are still open work.

Current implementation:

- [PublicMediaImage](../src/ViajantesTurismo.Catalog.Domain/Media/PublicMediaImage.cs) owns source
  identity, checksum, dimensions, processing status, accessibility, variants, and tour links.
- [Upload intake](../src/ViajantesTurismo.Catalog.Application/Media/MediaImageUploadIntake.cs)
  coordinates validated storage and metadata persistence.
- [LocalMediaObjectStore](../src/ViajantesTurismo.Catalog.Infrastructure/Media/LocalMediaObjectStore.cs)
  writes through a temporary file and replaces an existing destination; reads infer content type
  from the key and do not return a persisted application checksum.
- [S3ObjectStore](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/src/SharedKernel/SharedKernel.ObjectStorage.S3/S3ObjectStore.cs)
  (SharedKernel) sends content headers and optional checksum metadata; Put does not assert create-only semantics.
- [Reconciliation](../src/ViajantesTurismo.Catalog.Application/Media/MediaObjectReconciliationService.cs)
  compares referenced keys with inventory and supports optional orphan deletion with a grace period.
  Its scan is not a cross-store transaction or proof that a concurrent upload is inactive.

### Field ownership and deliberate duplication

| Field | Canonical owner | Permitted duplication and reconciliation direction |
| --- | --- | --- |
| Media ID, source/variant association, tour links, gallery order, tags | Catalog database | Do not reconstruct these from a bucket listing or object metadata |
| Alt text, caption, attribution, copyright, language, human/AI review state | Catalog database | Do not copy into object headers; update through governed Catalog commands |
| Reviewed photo credit, its review state and audit records | Catalog database (`PhotoCredits`, `PhotoCreditAuditRecords`) | Only a published credit reaches public output; never derived from the legacy attribution or copyright text. See [photo credits](bounded-contexts/Catalog.md#photo-credits) |
| Processing state and publication eligibility | Catalog domain/database, combined with owning tour publication state | Storage presence is necessary but insufficient; missing variants fail closed for public delivery |
| Original and derived byte content | Object store | Database records describe validated content but cannot recreate a missing original |
| Object key and role | Catalog database records/variant references | Storage uses the same opaque key to address bytes; a listed key alone creates no media record |
| Content type | Validated Catalog metadata for the application response | Object Content-Type may mirror validated type; mismatch requires re-probing bytes before repair, never trusting a client header |
| Byte length and dimensions | Values measured from accepted bytes and persisted by Catalog | Storage reports actual length; mismatch quarantines/reprocesses the object instead of silently editing editorial records |
| Content checksum and algorithm | Digest computed over accepted bytes, associated with the Catalog source/variant | Copy to object metadata for diagnostics/integrity verification; a metadata string alone is not proof of bytes. Current source checksum contract must be inspected before adding algorithm/version fields |
| Creation/review/processing timestamps | Catalog for business lifecycle | Provider LastModified is inventory/transport evidence only; it must not overwrite the business timeline |
| ETag, provider version ID, transport last-modified | Object provider | Optional opaque evidence in adapter/operation records; never interpret an ETag as a universal content hash |
| Private/public URI construction | Deployment/adapter configuration | Store keys rather than expiring or environment-specific signed URLs as durable identity |

Do not repair business metadata from a storage header. To repair a safe transport header, derive it
from validated database/byte evidence and use a reviewed provider operation. Do not mutate bytes
under a referenced key to reconcile metadata.

### Original, variant, and access policy

Originals are private processing inputs and may contain EXIF or other personal data. Public delivery
serves only approved processed variants after sanitization/EXIF removal and accessibility/publication
checks. Do not expose bucket listings, original URLs, credentials, or signed URLs through logs.
Variants have their own measured type/length/dimensions and must not borrow the original's checksum.

Use opaque application-generated relative keys with traversal validation and no personal names or
uploaded filenames. Storage-native lifecycle policies must not delete live database references.
Database-backed serving and application-managed reconciliation remain authoritative until a reviewed
provider lifecycle rule proves it respects references, in-flight work, retention, and recovery.

### Writes, retries, deletes, and deduplication

Treat each accepted original/variant identity as immutable: new content gets a new key and a new
reviewed reference. A retry may succeed as a no-op only when the intended identity and verified bytes
match; a different payload for an existing key is a conflict. Current adapters allow replacement, so
create-only/verified-retry behavior needs failing-first tests and a separate implementation change.
Do not advertise provider equivalence for that behavior today.

Write bytes before committing the corresponding ready/reference state, and preserve compensation
for database failure. Partial output never becomes publicly Ready. Retry transient failures within
bounded operation limits; preserve cancellation and report terminal failures without payloads.

Deduplication is a future intake optimization, not permission to share mutable keys. Compare a
verified digest plus algorithm/length and appropriate authorization scope, never ETag or filename
alone. Before sharing a physical object, define reference ownership and concurrent delete safety;
unlinking one media record must not delete bytes referenced by another. Keep current per-upload
ownership until that design and its tests are implemented.

Deletion requires explicit owned intent and a fresh check of all original/variant references plus
in-flight work. Use an agreed grace period; inventory age is a candidate signal, not deletion
approval. Do not delete from a potentially incomplete scan or after failed pagination. Accepting the ownership decision
authorized no deletion.

### Failure and repair authority

| Failure | Repair authority and action |
| --- | --- |
| Object write fails before metadata commit | Intake/processor reports failure; retain no ready reference; retry with the same intended identity only after verifying whether bytes were written |
| Object exists but database commit failed | Intake compensation removes only its owned unreferenced output; otherwise reconciliation reports an orphan candidate for later guarded cleanup |
| Database references a missing original | Catalog marks/unpublishes unsafe availability through its normal lifecycle, reports sanitized failure, and restores from approved backup or requests re-upload; never fabricate bytes |
| Variant missing or corrupt | Processor rebuilds to a new key from the retained trusted original, validates output, then commits references; do not serve corrupt content meanwhile |
| Same key with conflicting digest/length/type | Stop automatic repair and quarantine/escalate; inspect authoritative bytes and accepted metadata; never overwrite to make counts agree |
| Listing/delete failure | Preserve references and failed-operation evidence; retry boundedly; never treat inaccessible/partial inventory as an empty bucket |
| Delete races with upload/reference creation | Preserve bytes until active ownership is resolved; grace alone is insufficient. Implement claim/recheck protection before enabling unattended destructive cleanup |

### Provider equivalence and conformance

Local and S3-compatible providers must offer the same observable success/not-found, key validation,
stream disposal, cancellation, atomic visibility, pagination, and approved retry/deletion semantics.
They need not expose identical native headers or metadata capabilities. Missing capabilities are
explicit, not silently synthesized as trustworthy evidence. AWS documentation is background for S3
semantics, not proof SeaweedFS supports every AWS option.

Existing coverage to preserve:

- [Local object store tests](../tests/ViajantesTurismo.HostedTests/Catalog/Infrastructure/LocalMediaObjectStoreTests.cs):
  existing-reader stability across replacements.
- [S3 adapter tests](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/tests/SharedKernel.ObjectStorage.S3.Tests/S3ObjectStoreTests.cs)
  (SharedKernel): checksum metadata, not-found, pagination, key safety, and provisioning behavior.
- [Reconciliation tests](../tests/ViajantesTurismo.Catalog.UnitTests/Media/MediaObjectReconciliationServiceTests.cs):
  missing/orphan reports, explicit deletion, grace, and retryable failures.

Required conformance follow-ups: byte/hash round-trip, create-only conflict and identical retry,
partial/canceled write visibility, concurrent reference/delete races, duplicate shared-reference
protection, complete inventory failure, EXIF-stripped variants, private originals, and public-ready
filtering. Add failing tests before changing each production gap; provider mocks do not prove a
real storage server's conditional-write behavior.

### Migration and reconciliation sequence

1. Inventory existing database references and object headers read-only, with counts and sanitized
   mismatch categories. Verify backups and processing jobs before changing keys or storage settings.
2. Establish checksum algorithm/byte evidence and provider conformance for new writes. Existing
   unverified checksum strings remain unverified; backfill only from trusted actual bytes.
3. Introduce immutable keys for new outputs behind the existing application boundary. Migrate an
   existing object by copy, verify, then atomically update its database references. Keep old bytes
   during the recovery window; never overwrite the only copy.
4. Run reconciliation in report mode, resolve missing/corrupt references, and implement concurrent
   claim/recheck protection. Enable deletion only after a separately approved dry-run and recovery
   evidence. A code rollback cannot undo deleted bytes.

## Validation and operations

Offline tests sign URLs with test credentials and assert signed headers, expiry and invalid
request rejection. Existing adapter tests cover object operations, metadata, missing objects,
key validation and paging without a live cloud account. Deployment smoke testing remains
required for IAM, CORS, CDN origin access and provider-specific behavior. Cloud credentials,
service deployment and billable resources are outside the repository change.

For an adapter or provider migration, restore the approved package pin and lock files using the
[SharedKernel compatibility workflow](sharedkernel/development.md). Run the existing SeaweedFS and Catalog
upload integration suites. Before changing the deployed endpoint, verify that the destination contains the
expected objects under the application-owned keys and that type, checksums and publication URLs still match.
Validate scan refusal, timeout, and cancellation before permitting uploads. Keep the previous provider available
for rollback until the new configuration and its object inventory are verified. Compare private inventories in
the deployment environment and use operation names and counts in routine telemetry.

```bash
dotnet test --project tests/ViajantesTurismo.HostedTests --filter-class '*MediaInfrastructureContainerTests'
dotnet test --project tests/ViajantesTurismo.Catalog.Api.Tests.Api --filter-class '*MediaUploadOverKestrelTests'
```

References:

- [AWS SDK v4 presigned URL request](https://docs.aws.amazon.com/sdkfornet/v4/apidocs/items/S3/TGetPreSignedUrlRequest.html)
- [AWS SDK S3 examples](https://docs.aws.amazon.com/sdk-for-net/v4/developer-guide/csharp_s3_code_examples.html)
- [S3 presigned URL behavior](https://docs.aws.amazon.com/AmazonS3/latest/userguide/using-presigned-url.html)
