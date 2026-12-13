# API endpoint I/O and streaming contracts

This document records the stream and buffering contracts of the flows that exist in the repository today.
It adds no streaming framework. New incremental or realtime transports need a named consumer and measured
need first (see [Decisions not taken](#decisions-not-taken)).

## Media delivery (streamed)

Covers Catalog `GET /api/v1/public/catalog/media/{id}/{width}/{format}`, Catalog
`GET /api/v1/catalog/media/images/{id}/preview/{width}/{format}`, and the Public Web and Management Web
proxy endpoints that forward them.

| Concern | Contract | Tested in |
| --- | --- | --- |
| Direction and consumer | Server to browser, one image rendition per request | all rows below |
| Result type | `Results.Stream(content, contentType, enableRangeProcessing: false)` | `MediaStreamingContractTests`, proxy endpoint tests |
| Range | Not supported. A `Range` request returns `200` with the full body, no `Accept-Ranges`, no `Content-Range` | `MediaStreamingContractTests`, `PublicWebEndpointTests`, `ManagementWebEndpointTests` |
| Ownership and disposal | The opened object stream (Catalog) or upstream `PublicMediaObjectResponse` (proxies) is registered with `Response.RegisterForDispose[Async]` and disposed when the response completes | same |
| Upstream buffering | Proxies and typed clients use `ResponseHeadersRead` and `ReadAsStreamAsync`; the body is never copied into memory | disposal only: `PublicMediaObjectResponseTests`; buffering by code inspection |
| Headers | `X-Content-Type-Options: nosniff`; Catalog and Management responses are `no-store`; Public Web applies its published-content cache policy | `CatalogApiEndpointTests`, `PublicWebEndpointTests`, `ManagementWebEndpointTests` |
| Content type | Stored type must equal the requested rendition type, otherwise `404` | `CatalogApiEndpointTests` |
| Cancellation and disconnect | When the client disconnects mid-body, the stalled object read is cancelled through `RequestAborted` and the registered disposal still runs; the response is never buffered, so a slow consumer holds one pending read, not queued data | `MediaStreamingContractTests` (Catalog); proxies by code inspection |
| OpenAPI | `200` declares `image/avif`, `image/jpeg`, `image/png`, and `image/webp` as binary (`Stream` schema) and `404`; the preview also declares `400`. The generated artifacts are committed under `src/ViajantesTurismo.Catalog.Contracts.Http/OpenApi/`. No client is generated from them | `CatalogOpenApiMediaDeliveryContractTests` |
| Resume | None. Clients refetch the whole rendition | `MediaStreamingContractTests` |

## Buffered flows

| Flow | Direction | Bound | Why buffered | Decision |
| --- | --- | --- | --- | --- |
| Customer CSV import (`CustomerImportEndpoints.ReadCsv`) | Browser to API | `ContractConstants.CustomerImportMaxFileBytes` = 1 MiB, enforced while reading; oversize and cancellation tested. Three passes: bounded `SeekableContent` read, malware scan, `ReadToEnd` into a string | Malware scanning needs a seekable stream and the parser needs the whole text | Keep buffering. A 1 MiB file bounds the request at about 1 MiB of bytes plus about 2 MiB of string. |
| Finalized document download (`DocumentEndpoints`, `DocumentsApiClient`, Management Web proxy) | API to browser | The API checks one sealed body against its recorded length and SHA-256, then serves the verified `ReadOnlyMemory<byte>`. The Management client buffers the response. The template measured 49,481 bytes with the three staff-editable fields at 4,000 `<` characters each. Non-editable fields such as tour name and included services were below their maximum. | A newly finalized artifact is capped at 1 MiB and audited as one value. | Revision and list reads load artifact availability without the bytes. |
| Branding logo upload (`BrandingLogoIntake.Process`, `PUT /api/v1/branding/settings/logo`) | Browser to API | `BrandingLogoLimits.MaxUploadBytes` = 1 MiB, enforced by `RequestSizeLimitAttribute` and by the `SeekableContent` byte limit; 256 KiB memory spool threshold. Raw request body, not multipart | The signature check, malware scan, animation chunk walk, and decode need several seekable passes | Keep the lease. See [Branding logo flow](#branding-logo-flow). |
| Disposition history export and replay (`DispositionHistoryFile`, `POST /api/v1/operations/disposition-history/export` and `/replay`) | API to operator, and operator to API | `ContractConstants.DispositionHistoryExportMaxFileBytes` = 8 MiB, equal to the host request body limit. The export serializes at most `DocumentDispositionLimits.MaxExportEntries` (10,000) entries and refuses a larger file. The replay takes the raw JSON body: `RequestSizeLimitAttribute`, the `SeekableContent` byte limit counted while reading, a 1 MiB memory spool threshold, the malware scan of the exact bytes, then one JSON parse | The scan and the parse are two passes over a non-seekable body, and the replay plans over the whole history before it changes anything | Keep the lease. The file is JSON, so no signature peek applies; the declared media type must be `application/json` and the parser decides the rest. Unit tests cover the exact limit, one byte over it, an empty body, a stalled body with a cancelled request, scanner rejection and failure; no real-Kestrel wire test exists for this flow yet |
| Disposition history page in Management Web (`DispositionHistory.razor`, `DispositionHistoryApiClient`, `POST /operations/disposition-history/export`) | API to browser through Management Web, and browser to API through Management Web | Export: the client reads the API response with `ResponseHeadersRead` and the Management Web endpoint returns that stream as the attachment, so no copy of the file is held; the API bounds the file at 8 MiB. Replay: `IBrowserFile.OpenReadStream` with `ContractConstants.DispositionHistoryExportMaxFileBytes` and the page's lifetime token, sent as `StreamContent`; the page refuses an empty or larger file before reading it | Management Web only relays. The API holds the limit, the scan and the verification, so a second buffer or scan in Management Web would add memory use and no control | Keep both directions as one forward pass. The download name is accepted from the API only in the shape the API produces. Component tests cover the exact limit, one byte over it, an empty file and cancellation when the page is left; endpoint tests cover the relayed headers and body; a hosted browser test downloads a real export and sends it, and a modified copy, to the replay |

Any change to these flows must keep malware scanning, the size limit, authorization, audit, privacy, and
`no-store` headers.

The artifact migration copies sealed bytes to `DocumentArtifactBodies` in the same transaction that removes the old
column. The size constraint applies to subsequent writes. Existing bytes, including artifacts above the new 1 MiB cap,
remain available under the same authorization and lifecycle rules. The reverse migration copies the bytes back.
[PostgreSQL check constraints on existing data](https://www.postgresql.org/docs/current/sql-altertable.html#SQL-ALTERTABLE-NOTES)

### Customer import circuit retention

The Management Web component holds the selected CSV as `ReadOnlyMemory<byte>` while the user
reviews duplicates. It records the remapped header names and only the row fields changed by
completed mixed decisions. Each upload reconstructs the effective CSV from that state. Canonical
uploads share the selected buffer through the multipart client. When the mapping or mixed
choices change the CSV, encoding produces one temporary upload payload.

The column review reuses the selection-time CSV parse to show known header labels and suggestions
based on the shape of at most the first five data rows. Management Web evaluates those samples
locally and shows the reason without displaying individual values until the normal preview.
Staff resolve ambiguous mappings and confirm the preview before the Admin
endpoint receives the file. The Admin endpoint still scans the upload before it parses or stores data.

The component test holds independent imports at their HTTP boundary until all are in flight.
It then releases the responses, waits for duplicate resolution, and counts the distinct
backing arrays retained by each component's workflow state. With 1 MiB files whose headers
require remapping, the retained payload dropped from 2 MiB to 1 MiB per circuit.

| Concurrent imports | Before | After |
| ---: | ---: | ---: |
| 1 | 2 MiB | 1 MiB |
| 4 | 8 MiB | 4 MiB |
| 8 | 16 MiB | 8 MiB |

The canonical control retained one 1 MiB buffer in both runs. These figures cover retained CSV
arrays at duplicate resolution. Transient parser, encoder and transport allocations have their
own lifetimes.

```bash
dotnet test --project tests/ViajantesTurismo.Management.Web.Tests/ViajantesTurismo.Management.Web.Tests.csproj \
  -c Release --filter-class '*ImportCustomersBufferRetentionTests' --report-xunit-xml
```

## Upload and import pass trace

Each upload flow reads the request stream once through one `SharedKernel.IO.SeekableContent` lease and rewinds before
each pass. A seekable source at position zero passes through after one bounded counting pass; anything else spools to
memory up to the flow's threshold and then to a private temporary file. The lease never disposes the source, so the
endpoint keeps owning and disposing `IFormFile.OpenReadStream()`.

| Flow | Lease and spool threshold | Passes over the content |
| --- | --- | --- |
| Customer CSV import (`CustomerImportEndpoints.ReadCsv`) | Threshold equal to the 1 MiB file maximum | Scan of the raw bytes, then one content-sized array for parsing, because the result outlives the stream |
| Media upload intake (`MediaImageUploadIntake.Accept`) | `SpoolMemoryThresholdBytes` (1 MiB) against the 5 MiB maximum | 12-byte header peek, scan, decode probe, SHA-256, object store `Put`; every pass receives the caller's stream instance |
| Branding logo upload (`BrandingLogoIntake.Process`) | 256 KiB, over the raw `HttpRequest.Body` | 12-byte signature peek, scan, animation chunk walk, decode and re-encode, SHA-256 of the output; the re-encoded result is at most 40 KiB |

- Retained memory per request is bounded by the configured maximum: 1 MiB for CSV (plus about 2 MiB of string) and
  `ContractConstants.MaxMediaUploadBytes` = 5 MiB for media. A seekable media upload is never copied.
- The validator runs before the scan, oversize input maps to the invalid result, and the scanner fails closed.
- The CSV text is parsed in conflict detection, the workflow, and the command handler. That repeated parsing, not
  buffering, dominates the CSV cost; parsing once from the UTF-8 bytes is measured by `CsvParseBenchmarks` in the
  file-scanning benchmark project.
- The local object store rewinds a seekable stream, copies at most the declared length into a temporary file while
  hashing it, refuses a shorter or longer stream and a wrong `sha256:` checksum (deleting the temporary file), and then
  moves it into place.
- A unit test runs the media intake over a 4 MiB seekable stream and asserts that the managed allocation on the calling
  thread stays far below the payload. Declared-versus-received length, the size limit, cancellation, fail-closed scanner
  handling, scan-before-parse for CSV, and the non-seekable path keep their own tests.
- Native Magick.NET memory, what `new MagickImage(stream)` buffers internally, and the SharedKernel S3 provider are not
  covered by these bounds.

On a production-shaped benchmark host (`VT_UPLOAD_MODE=seekable`, `POST /upload/scan-seekable`, with a
`GET /diagnostics` route for allocation and GC counters), the lease keeps allocation and gen2 collections far below a
copy into a `MemoryStream` once several uploads are in flight. A single upload pays for the extra counting pass. The
host has no Magick.NET decode, real scanner, object store, validator, rate limiter or authentication, so the real
endpoints show a smaller relative gain.

### Upload concurrency decision

Owner default, pending owner review.

The Catalog media upload and the Admin customer import keep their admission controls and get no concurrency
limiter. The API replica memory limit is left to the deployment target, which has not been chosen. When it is, size the
replica from the measurements below, or derive a concurrency limit from that memory limit. A limiter, if added,
needs a failing real-HTTP test first that shows the request over the limit receiving its contract status.

Admission controls:

| Endpoint | Per remote IP | Request body | Deadline | Other |
| --- | --- | --- | --- | --- |
| Catalog tour image upload | 20 requests per minute, shared with Catalog mutations (`CatalogSecurityBaseline`) | 5 MiB + 16 KiB (`RequestSizeLimitAttribute`), file at most 5 MiB | 2 minutes (`multipart-upload` request timeout) | Authorization required |
| Admin customer import and commit | 5 requests per minute (`AdminSecurityBaseline`) | 1 MiB + 32 KiB, file at most 1 MiB | 2 minutes (`multipart-upload` request timeout) | Authorization required |
| Both hosts | | 8 MiB Kestrel backstop | Minimum body rate 1 KiB per second after a 5 second grace | |

A slow client cannot hold an upload open past the 2 minute deadline, and one that sends below 1 KiB per second is cut off
sooner. Within those bounds, the rate limits cap requests started per minute per IP, not requests in flight. A 2 minute
span touches at most three fixed windows, so one IP can hold at most 60 Catalog uploads or 15 Admin imports in flight.
More IPs or more authorized users raise that bound.

Measured memory per upload in flight:

- A production-shaped scratch host that copied each upload into a `MemoryStream` used about 8 to 12 MiB per in-flight
  5 MiB upload: about 190 MiB above idle at 16 in flight and 535 MiB at 64, with no errors or out-of-memory.
- Two fresh local Aspire runs on Linux used the real Catalog and Admin APIs with authenticated Kestrel, ClamAV, SeaweedFS
  and PostgreSQL. They sampled the API process RSS every 10 ms. Catalog uploads of 4.3 MB PNGs rose from about 230 MiB to
  260 to 266 MiB at 1 in flight, 293 to 302 MiB at 4, and 325 to 327 MiB at 8. Every upload returned `201`.
- Admin imports of 929,044-byte CSVs with 3,600 rows rose from about 225 MiB to 405 to 451 MiB at 1 in flight, and to
  921 to 945 MiB at 4. Every import returned `200`. Parsing, validating and saving the rows costs far more than the
  1 MiB upload buffer, so size the Admin replica from the import figure, not from the upload size.

These are local single-process observations. They do not include the scanner, object store, database or file cache, and
they cannot set a production concurrency limit by themselves.

## Catalog media intake flow

`MediaImageUploadIntake.Accept` handles the Catalog gallery upload:

1. Bounded read through `SeekableContent` (limit `MediaUploadValidationOptions.MaxLengthBytes`), then `MediaUploadValidator`
   checks the declared type against the allow-list (AVIF, JPEG, PNG, WebP), the file extension against that type, and the
   first 12 bytes against the type's signature. A signature that belongs to a different allowed type is refused with the fixed
   copy "File signature does not match the allowed content type." and nothing from the upload is echoed.
2. Pass the configured malware scan and check for a matching upload in the authorized gallery. A matching upload reuses the
   existing image if it meets the current decode limits. See
   [Duplicate Catalog uploads](media-image-processing.md#duplicate-catalog-uploads).
3. Sanitize and decode a new image with pixel limits. The sanitizer identifies the actual image format and ImageMagick
   decodes it for the size check. The stored `ContentType` is the canonical lower-case type, such as `image/jpeg`.
4. Hash, then `IObjectStore.Put`, then outbox and metadata in `Compensation.CompleteOrCompensate`. If a later step fails or the
   request is cancelled, the object is deleted on a separate token that times out after 10 seconds
   (`MediaObjectCompensation`), so a cancelled request still removes the object it wrote. The original exception keeps flowing;
   a delete that fails is left to `MediaObjectReconciliationService`. The variant handler deletes nothing, because a
   concurrent delivery can have published the same variant keys; the reconciliation removes variants without an image.
5. The upload transaction commits the new image, its tour links, its processing wake-up, and the ordered photo
   append with its separate placement wake-up. A change of the gallery or of the tour publication in the
   meantime fails the upload with `409`. See [Changes at the same time](media-image-processing.md#changes-at-the-same-time).
   Duplicate uploads exit before writing either wake-up. The placement write uses identifiers only.

Animated PNG and WebP uploads are accepted. Catalog serves a still rendition built from the first
frame. The shared upload picker tells staff this for file selection, folder selection, and drops.
See [Media image processing flow](media-image-processing.md#animated-images). AVIF image sequences are not detected.

## Branding logo flow

`PUT /api/v1/branding/settings/logo` (`BrandingEndpoints.UploadLogo`) takes the image as the raw request body, not as
multipart. `BrandingLogoIntake.Process` runs these steps; each rewinds the lease before the next:

1. Declared `Content-Type` is parsed as a media type and must be `image/png`, `image/jpeg`, or `image/webp` (case-insensitive;
   parameters such as `charset` are ignored). A missing, malformed, comma-separated or other value, including SVG, is `400` on
   `ContentType`.
2. `SeekableContent.Create` copies the body with a 1 MiB limit and a 256 KiB memory spool threshold. An empty or oversize body
   is `400` on `Content`. The endpoint also carries `RequestSizeLimitAttribute` at 1 MiB.
3. Signature check of the first 12 bytes against the declared type.
4. Malware scan of the lease: rejected is `400`, a scanner failure is `503`, and the failure type is the only thing logged.
   Nothing past the signature peek is parsed before the scan approves.
5. Animation chunk walk for PNG (`acTL`) and WebP (`VP8X` flag, `ANIM`, `ANMF`); animated, truncated or overrunning files are
   `400`. The walk is bounded by the 1 MiB limit and built on the pure functions in `ImageChunkParser`. See
   [Upload and binary data guidelines](UPLOAD_AND_BINARY_DATA_GUIDELINES.md#intake-order).
6. Decode within 2048 x 2048 pixels and 4,000,000 pixels, then re-encode to WebP trying seven size and quality variants until
   one is at most 40 KiB; otherwise `400`.
7. The result is a `BrandingLogo` (`ReadOnlyMemory<byte>`) addressed by its SHA-256 and stored once in
   `branding."BrandingLogos"` (`bytea`, written from an internal `byte[]`).
8. `GET /api/v1/public/branding/logo/{sha256}` serves it with a long `immutable` client cache, a strong `ETag`, and `nosniff`.
   On an output-cache miss, an anchored pattern validates the address before the store is read. The store checks the WebP
   media type and hashes the stored bytes before serving the logo.

The endpoint requires `BrandingWrite`, `If-Match`, and the Branding mutation rate limit. The flow is documented in
[Branding](branding.md#logo).

## Upload disconnect, slow clients, and timeouts

`CustomerImportUploadOverKestrelTests` (Admin) and `MediaUploadOverKestrelTests` (Catalog) drive the customer import
(`/customers/import`, `/customers/import/commit`) and tour image upload endpoints over real HTTP on a loopback Kestrel
server, not TestServer, with fake scanners and stores.

| Behavior | Observed contract |
| --- | --- |
| Client aborts mid-body | The request ends before the endpoint body runs: either the request token fires or the framework answers the incomplete multipart body with `400`, and which one is visible first is a race. The scanner is never called and nothing is persisted. The framework reads the form before the endpoint body, so the endpoint never starts |
| Slow client, small chunks | Completes; the scanner receives the exact bytes once, only after the last chunk was sent. Body reads are at most 81,920 bytes |
| Request over the `RequestSizeLimit` | `413` from Kestrel before the body is read; no scan, nothing persisted |
| File over the file limit but within the request limit | `400`; no scan, nothing persisted |
| Multipart form above its section count or conflict-resolution budget | `400`; no scan, nothing persisted |
| Stalled client below a minimum body data rate | `408` from Kestrel; no scan, nothing persisted |
| Multipart upload reaches its application deadline while reading the body | `504`; no scan, nothing persisted |

`BrandingLogoUploadOverKestrelTests` drives the raw logo `PUT` through the same loopback wire harness.
Kestrel returns `413` for oversized uploads with a declared content length and for chunked uploads.
The declared-length request is rejected before any body read. A client below the configured minimum body data rate
receives `408`. Oversized, stalled, and mid-body disconnect requests leave the scanner and store untouched.

The slow-client test gates each chunk and checks that the scanner reads the original image once, after the final chunk.
Cancellation while scanning closes the file-backed lease, deletes its temporary file, and leaves the logo store empty.

### Transport and form limits

Admin and Catalog use an 8 MiB Kestrel request body backstop. This leaves about 3 MiB of headroom
above the largest current endpoint budget and covers endpoints with no explicit content budget.
The framework defaults are 30,000,000 bytes and 240 bytes per second with a five-second grace
period. Both hosts require 1 KiB per second and use the five-second grace period for the initial
burst. They pin the framework's 30-second header deadline and 130-second idle keep-alive timeout.
The Admin and Catalog multipart wire tests exercise the configured rate on their real hosts with
no test override.
See [Kestrel server limits](https://learn.microsoft.com/dotnet/api/microsoft.aspnetcore.server.kestrel.core.kestrelserverlimits?view=aspnetcore-11.0).

| Endpoint | Total request body | Multipart section size | Count of multipart sections |
| --- | ---: | ---: | ---: |
| Customer import | 1 MiB + 32 KiB | 1 MiB | 1 file |
| Customer import commit | 1 MiB + 32 KiB | 1 MiB | 1 file and 1 optional conflict-resolution field |
| Catalog tour image upload | 5 MiB + 16 KiB | 5 MiB | 1 file and up to 2 text fields |
| Branding logo upload | 1 MiB | Raw image body | Raw image body |

ASP.NET Core applies the multipart section limit to file and text parts. Its `ValueLengthLimit`
and `KeyLengthLimit` apply to URL-encoded forms. For multipart forms, the section and total body
limits cap text bytes during parsing, and the framework's per-section header limit bounds field
names. Import commit checks the decoded conflict resolutions' UTF-8 byte count against the 16 KiB
field budget before scanning. Catalog retains its field-specific domain validation for captions and
alternative text. The multipart memory threshold stays at 64 KiB and
larger file sections spool to temporary storage.
See [ASP.NET Core form parsing](https://github.com/dotnet/aspnetcore/blob/v11.0.0/src/Http/Http/src/Features/FormFeature.cs).

### Application deadlines

Customer import, import commit, and Catalog tour image uploads have a two-minute application
deadline. This gives the 5 MiB maximum multipart upload time to transfer alongside ClamAV's default
30-second scan, validation, processing, and storage. The request body passes the deadline token into
the framework's multipart reads without adding a buffer. The multipart deadline wire tests shorten
the policy and leave the client connected with a partial form to verify the `504` response.

The Branding logo `PUT` has a 60-second application deadline. This gives the 1 MiB upload,
image processing, and storage a budget alongside ClamAV's default 30-second scan timeout.
Two Kestrel tests shorten the named policy to verify cancellation during body intake and scanning.
The scan test also verifies removal of the temporary file. All application upload deadlines start after
authorization and rate limiting. If cancellation ends the request before a response starts, the request
timeout middleware returns `504`.
See [ASP.NET Core request timeouts](https://learn.microsoft.com/aspnet/core/performance/timeouts).

### Rate-limit partitioning and browser requests

Admin imports share five requests per minute per remote IP. Catalog image uploads share Catalog's
mutation budget of 20 requests per minute per remote IP. Branding management settings reads and
updates, logo uploads, and logo deletion share a separate budget of 20 requests per minute per remote IP.
Each API applies trusted forwarded headers before evaluating the partition. Clients behind the same
proxy or NAT share a budget if the API observes the same remote address, and IPv6 clients whose addresses have
the same first 64 bits share one. These fixed windows are
request admission budgets. The separate in-flight limit decision needs a deployed replica memory budget
and measured memory use with the production host, scanner, and stores.

Branding logo `PUT` and `DELETE` use the Branding CORS policy and require a bearer token with
Branding write permission. Browsers may preflight requests from origins listed in
`Security:Cors:AllowedOrigins`. CORS responses omit `Access-Control-Allow-Credentials`. The Management Web BFF
applies antiforgery to its own cookie-authenticated surface.

## Decisions not taken

No `IAsyncEnumerable<T>` endpoint, SSE endpoint, WebSocket protocol, SignalR hub, gRPC streaming, or
HTTP/3 mandate exists or is planned. Each needs a named consumer, direction, media type, limits,
cancellation, disconnect, resume, and error semantics, and HTTP/2 or HTTP/3 needs evidence through the
complete proxy and load-balancer path with fallback retained.

### Media delivery protocol

Keep the current protocol configuration for Public Web media and the Management Web document proxy.
The first delivery case to reconsider is a visitor opening a tour with several Catalog image renditions
through Public Web's `/catalog/media/{id}/{width}/{format}` endpoint.

A local .NET 11.0.100 probe ran the real Public Web route on loopback Kestrel with a synthetic Catalog
stream. One reused client requested exact HTTP/1.1. After five warm-up requests per size, 30 sequential
requests per size returned `200`, negotiated HTTP/1.1, and delivered the complete body. The measurements
span sending the request through reading the final byte.

| Rendition body | Median | 95th percentile |
| --- | ---: | ---: |
| 64 KiB | 0.243 ms | 0.389 ms |
| 512 KiB | 0.562 ms | 1.291 ms |

This baseline covers the route and its downstream client connection on one machine. A production
comparison needs the selected edge and load balancer, an actual Catalog store, and parallel image
requests under representative bandwidth and latency. Run each configuration through the complete route,
record negotiated protocols at each hop, and confirm the existing fallback on clients without newer
protocol support. Repeat authorization, cache, range, and disconnect checks before changing either delivery
path. The [production readiness record](operations/production-readiness.md) tracks the deployment target.
[Kestrel HTTP/3 deployment guidance](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/http3)

## Related

- [API request shape policy](API_REQUEST_SHAPES.md)
- [Upload and binary data guidelines](UPLOAD_AND_BINARY_DATA_GUIDELINES.md)
- [File and stream benchmark baselines](file-and-stream-benchmark-baselines.md)
