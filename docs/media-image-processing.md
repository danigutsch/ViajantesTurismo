# Media image processing flow

This page documents the Catalog media processing flow.

Management Web queues up to ten images from one native selection. Each image has its own description,
caption and upload status. The page opens one browser stream at a time and sends it through the existing
authenticated multipart endpoint. The picker uses the shared 5 MiB file limit for early feedback, and
Catalog revalidates each request. Selecting a new batch replaces the previous selection.
Dropping files over the image picker uses the same queue, validation, and sequential uploads.
Keyboard users can browse from the native picker.

Browsers with folder selection support can choose an image folder from a separate native picker.
Browsers that expose dropped directory entries can also drop folders over the image picker.
Dropped directories are read in pages and each folder selection is limited to ten images, 5 MiB
per image, and 50 MiB in total. A folder that exceeds a limit leaves the current queue in place.
Only file basenames and the existing upload description and stream metadata reach Catalog.

## Current implemented flow

```mermaid
sequenceDiagram
    participant Upload as Upload intake
    participant Store as IObjectStore
    participant Event as MediaImageOriginalStoredIntegrationEvent
    participant Handler as MediaImageOriginalStoredIntegrationHandler
    participant Images as IPublicMediaImageStore

    Upload->>Store: Put original object
    Upload->>Images: Save metadata as Pending
    Upload->>Event: Publish typed original-stored event
    Event->>Handler: Handle at least once
    Handler->>Store: OpenRead original object
    Handler->>Handler: Normalize and create variants
    Handler->>Store: Put deterministic variant keys
    Handler->>Images: Upsert Ready metadata with variants
```

## Retry and idempotency model

```mermaid
flowchart TD
    A[Processing event delivered] --> B{Already completed by idempotency key?}
    B -->|Yes| C[Skip]
    B -->|No| D[Open original]
    D --> E[Generate thumbnails, icons, and responsive variants]
    E --> F[Write deterministic keys: media/id/version/name.format]
    F --> G[Upsert variant metadata]
    G --> H[Mark processing Ready]
    D -->|Invalid image| I[Mark processing Failed]
```

The typed event id is the idempotency key for inbox-style consumers. Variant object keys use the
media id, processing version, variant name, and format so replay overwrites the same objects instead
of appending duplicate variants.

## Shared intake order

The Catalog media upload and the Branding logo upload share the intake order: bounded read through
`SeekableContent`, a small signature peek, malware scan, decode with pixel limits, then hash and store (the logo is first
re-encoded to at most 40 KiB). Decode limits come from `ImageProcessingLimits`: the Catalog values are options
(`MediaUploadValidationOptions`); the Branding values are 2048 x 2048 pixels and 4,000,000 pixels. A Catalog photo must be
at least 320 pixels wide, the width of the smallest public size, because a narrower one could never be shown. The
Branding flow also walks container chunks before the scan to refuse animated images, which is a documented deviation; the
Catalog flow does not. See
[Upload and binary data guidelines](UPLOAD_AND_BINARY_DATA_GUIDELINES.md#intake-order),
[API I/O and streaming contracts](API_IO_AND_STREAMING.md#branding-logo-flow), and [Branding](branding.md#logo).

The stored content type is derived from the validated type, not copied from the client: the validator matches the declared
type, the extension, and the file signature, and the intake stores the canonical lower-case type. The shared decode probe does
not expose the decoded format, so the signature class stands in for it. Compensation deletes use a separate 10-second token so a
cancelled request still removes its stored original; see
[Catalog media intake flow](API_IO_AND_STREAMING.md#catalog-media-intake-flow).

### Repeated Catalog uploads

Every upload carries the required form field `imageId`, the identifier that the caller chose for the image. The picker
chooses one per selected file and keeps it when the file is sent again. An upload whose `imageId` is already stored
answers `409` with the problem code `already_created` and stores nothing. The lookup runs with the duplicate check below,
and the primary key refuses a second row when two requests run at the same time. When the description or the caption on the page differs
from the stored image, the page says that the latest text is not saved and links to the image review page.

### Duplicate Catalog uploads

The upload endpoint returns the existing image with its current metadata when a request with a new `imageId` matches the
content of a prior upload. The
response uses the usual `201 Created` status, image ID, and `Location`. It creates no additional gallery entry, original,
or variant-processing event. The endpoint authorizes the target gallery before the lookup.

The private, versioned fingerprint combines the SHA-256 digest of the original bytes, the original byte count, the canonical
media type, the exact set of gallery IDs, and the normalized alt text, caption, and tags.
Gallery order and cover status come from the server. Different original bytes or gallery and
editorial inputs create separate images. An edit to the original's gallery ownership or editorial attributes invalidates its
prior fingerprint.

Each upload that passes the size, type, and signature checks reaches the configured malware scanner. Its verdict allows a
lookup before sanitizing, decoding, or writing a new original. The existing image must meet the current decoded-size limits.
Equal fingerprints represent the same upload identity, and a unique index allows one image for each. When two identical
uploads run at the same time, one is stored and the other fails as described below. Its retry returns the stored image.
Bump the fingerprint version when a change in intake policy requires existing bytes to run through sanitization or decoding again.
The fingerprint and storage keys are private and omitted from upload response fields and duplicate lookup telemetry.

### Changes at the same time

An upload, a processing run and a description review each save once. A save that meets another change stores nothing:

| What changed first | What detects it |
| --- | --- |
| The same image, such as a review during processing | The version of the stored image |
| The place in the tour gallery, or an identical upload | The unique indexes on the placement sequence and the fingerprint |
| The publication of the tour, for an editor who cannot publish | The publication revision of the tour stream. See [Catalog](bounded-contexts/Catalog.md#gallery-permission-and-publication) |

An upload, a draft or a review answers `409`, and the page keeps the typed text and asks the person to try again. When
the image itself changed, a draft or a review answers `412`. See [Changes by
others](media-accessibility-review.md#changes-by-others). The processing handler fails, and the next delivery of the
message processes the image as it is then. The variants of a failed delivery stay in the object store, because their
keys depend only on the image and the processing version and another delivery can already have published them. The
next delivery writes them again, and `MediaObjectReconciliationHostedService` reports the ones that no image refers
to. It never deletes them: deleting orphans needs claim/recheck protection first (see
[Media cloud storage](media-cloud-storage.md#order-of-the-open-work)), so unreferenced variants remain until then.

## Animated images

Catalog serves a still image from the first frame of animated uploads. The shared upload picker
explains this for file selection, folder selection, and drag and drop.

Catalog gallery uploads may be animated WebP or animated PNG (APNG), and are accepted by policy; there is no animation check.
The pipeline reduces them to a still image: the decode probe and every variant (WebP, JPEG, AVIF, ICO) are built from the first
frame only, so the stored original stays animated but no served rendition is (ICO is built the same way but is not covered by
the test). `MediaAnimatedImageProcessingTests` shows a
two-frame animated WebP producing a one-frame variant for each output format (WebP, JPEG, AVIF). No test covers APNG input:
Magick.NET cannot write APNG on every platform (the CI runner produced an empty file), and ImageMagick is documented to read
only the default image of an APNG, which is unverified here. This is current behaviour of
`MagickImageProcessor` in the pinned SharedKernel package and is not changed here. Animated AVIF sequences (the `avis` brand)
are accepted by the signature check and are likewise not inspected. The Branding logo is different and refuses animation.

CloudEvents remains a transport envelope only; the application contract is the typed integration
event.
