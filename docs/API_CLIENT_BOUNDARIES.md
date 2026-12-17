# API Client Boundaries

This repository keeps shared API client interfaces and HTTP implementations in the owning HTTP contract
project. Apps configure base addresses and keep UI fallback behavior local.

## Current contract-owned HTTP clients

`ViajantesTurismo.Admin.Contracts.Http` owns these typed HTTP client implementations:

- `BookingsApiClient`
- `CustomersApiClient`
- `DocumentsApiClient`
- `ToursApiClient`

`ViajantesTurismo.Catalog.Contracts.Http` owns these typed HTTP client implementations:

- `CatalogToursApiClient`
- `PublicContentApiClient`
- `PublicCatalogApiClient`

Branding HTTP DTOs, typed clients, and route segments belong to ViajantesTurismo-owned Branding
contract modules. `SharedKernel.Branding` owns only pure validation and normalization.
`ViajantesTurismo.Catalog.Api` mounts the
Branding routes, and Branding clients resolve to the Catalog API destination. The host owns the API
version prefix and base-address wiring, while the Branding module owns its route segments, defaults,
persistence behavior, authorization, and cache policy.

The Management Branding client returns `HttpOutcome<T>` like the Admin and Catalog clients. A successful
`GET` carries the source epoch/revision plus a strong opaque ETag, taken from the outcome's `ETag`; a
weak or missing tag cannot guard a full-state `PUT`, so it is a malformed body. The client sends an
RFC 9110 `If-Match` precondition for full-state `PUT`. It treats entity tags as
opaque, defaults to the exact GET validator, and does not reimplement strong comparison or classify
valid lists, weak tags, or `*` as malformed on the request side. The server's 412 false precondition and
428 missing precondition surface as unexpected-status outcomes that keep their status code, and a 400
without validation errors, such as a rejected `If-Match` syntax, surfaces as a malformed body with status
400. A 400 with validation errors is a validation problem. Neither the HTTP client nor resilience handlers
retry a 412 full-state mutation automatically; the editor reloads and deliberately reapplies or merges.
Because the server normalizes the document and allocates a revision, successful `PUT` omits `ETag` and
the client performs `GET` before the next edit. That response atomically replaces the editor's document,
source epoch, source revision, and validator; the client never attaches a later validator to the earlier
`PUT` body. Tests cover an intervening writer between `PUT` and `GET`.

Contract test projects also contain OpenAPI document clients that are test-local helpers, not app clients.

## Contract-owned rules

- Put shared `I*ApiClient` interfaces and implementations in the owning `.Contracts.Http` project when apps or tests consume the seam.
- A contract project owns a client only for the API surface it also owns. Cross-context or cross-app convenience clients stay in
  the consuming app until the API contract owner accepts the seam.
- Do not add Branding operations to Catalog contract clients merely because Catalog.Api hosts
  the target module. Branding keeps its ViajantesTurismo-owned HTTP contract and client boundary.
- Keep one interface per cohesive API seam. Do not add broad gateway or facade clients just to group unrelated endpoints.
- Put response outcome shapes with their `I*ApiClient` interface in the owning `.Contracts.Http` project, as
  [ADR-031](adr/20260702-contract-owned-api-clients.md) decides. DTOs that are not specific to one HTTP client belong in
  `.Contracts.Application`.
- Keep contract clients AOT-compatible. Use per-client `JsonSerializerContext` types and pass generated
  `JsonTypeInfo<T>` metadata to HTTP JSON calls.
- Use source-generation-backed JSON for enum serialization too. Prefer `JsonStringEnumConverter<TEnum>` or
  `JsonSourceGenerationOptionsAttribute.UseStringEnumConverter`; do not add the reflection-based non-generic
  `JsonStringEnumConverter` in Native AOT-compatible contract projects.
- Use the shared `ContractValidationProblemDto` shape for validation problem response parsing. Do not depend on
  ASP.NET Core `ProblemDetails` or `ValidationProblemDetails` from contract projects.
- Outcome shapes should model caller-visible response branches such as success, validation problem, not found,
  unauthorized, forbidden, conflict, malformed body, empty body, and unexpected status when the endpoint can return them.
- Keep outcome shapes endpoint- or client-specific until at least two real clients share the same shape.
- Add logging or activity tags in contract clients when outcomes expose non-success branches that callers need to
  diagnose.
- Never log response bodies, request bodies, headers, customer fields, validation error text, file names, or other PII from
  contract clients. Log bounded route-independent fields only.

## App-local rules

- Configure contract-owned typed HTTP clients in the consuming app project with the app-specific base address.
- Treat factory-created typed clients as short-lived services. Do not inject typed clients into singleton services; use a
  named client or a long-lived `HttpClient` with `SocketsHttpHandler.PooledConnectionLifetime` when singleton usage is needed.
- Avoid `IHttpClientFactory` for cookie-dependent clients unless handler isolation is explicitly designed. Handler pooling can
  share `CookieContainer` instances and handler recycling can drop cookies.
- Configure bounded outbound concurrency, such as `MaxConnectionsPerServer` or HTTP/2, when a client can issue many parallel
  HTTP/1.1 requests.
- Keep raw `HttpClient` usage inside contract-owned typed client implementations; component code should depend on
  `I*ApiClient`.
- Keep app fallback behavior outside contract clients. For example, a missing `Location` header can be returned as a
  successful outcome without a location; the app decides whether to navigate to a safe fallback route.
- Keep UI wording, retry prompts, navigation decisions, and feature-specific fallback state in the consuming app.
- Do not introduce shared helper abstractions until at least two current clients use the same response shape.

## Ownership checklist

Use this checklist before adding or moving an API client into a contract project:

- The owning `.Contracts.Http` project also owns the route client or published HTTP contract being called.
- At least one app or test consumes the seam through an `I*ApiClient` interface.
- The client behavior is part of the contract boundary, such as validation-problem parsing or documented response branches.
- The client can stay AOT-compatible without ASP.NET Core MVC dependencies.
- App-specific base addresses, resilience policy selection, UI fallback, and user messaging remain outside the contract project.

If any item is false, keep the client app-local until the contract boundary is clearer.

## Shared outcome model

Admin, Catalog, and Branding JSON clients use the shared contract outcome shape for caller-visible HTTP branches:

- `HttpOutcome` carries `Kind`, `StatusCode`, optional `Location`, optional `ValidationErrors`, the `ProblemCode` of a
  problem response, and an optional diagnostic `Message`.
- `HttpOutcomeKind` models success, validation problem, not found, unauthorized, forbidden, conflict, failed and
  missing precondition, empty body, malformed body, unsupported content type, unexpected status, timeout, and transport
  failure.
- The Web app maps non-success outcomes to user-focused UI errors and keeps navigation fallback local to the component.
- Caller cancellation, programmer errors, and local upload-stream read failures remain exceptions. This preserves request
  cancellation and lets upload callers retain their file-specific error messages and progress behavior.
- Streaming media retains explicit response-stream ownership, while buffered document downloads retain their existing
  artifact contract. Neither is wrapped in a materialized JSON outcome.

### Repeated creates

A create sends an identifier that the caller chose, as the
[coding guidelines](CODING_GUIDELINES.md#caller-sent-identifiers-for-created-records) describe. A repeat answers `409`
with the problem code `already_created`.

- A page chooses the identifier when its form opens and sends the same one for every submit of that form. A new form
  gets a new identifier.
- The API clients and the pages compare `HttpOutcome.ProblemCode` with the constants of `ApiProblemCodes`.
- On `already_created` a contract client returns `HttpOutcomeKind.Conflict` with the `Location` of the existing record.
  A hold, a hold release and an image upload also return the record itself, read again. No other conflict has a location.
- Every other `409` stays `HttpOutcomeKind.Conflict` without a location, and the page shows its own message.

A repeat does not prove that the latest values are stored: the person can edit the form after a lost reply. Every create
form therefore submits through `RepeatedCreate<TRequest>` of `SharedKernel.HttpClients`, and shows the `RepeatedCreateNotice`
of `SharedKernel.Blazor`.

The public content editor creates and updates with the same `PUT`. A create sends no entity tag, so a repeat finds a stored
entry and answers `428`, or `already_created` when two requests run at the same moment. The client returns both as the
conflict with a location. The page decides about the other conflicts by the problem code, and keeps the text:

- `content_key_in_use`: another entry uses the key.
- `content_key_cannot_change`: an earlier save stored the entry with another key, and an entry keeps its key.

| What the API has | What the page does |
| --- | --- |
| The current values | Follows its normal success path |
| Earlier values of this form, and the update endpoint takes every value of the form (tour, customer, public content entry) | Keeps the form, says that the latest changes are not saved yet, and offers **Save changes**, which calls the update endpoint |
| Values that this form never sent (tour, customer, public content entry) | Updates nothing, says that someone else changed the record, and links to it |
| Other values, and no such update endpoint (booking, staff member, subject request, hold, hold release, image description) | Keeps the form, says that the latest changes are not saved, and links to the record |

- When every attempt sent the same values, those are the stored ones. Otherwise `RepeatedCreate` reads the record, and
  treats the values as not saved when the read fails.
- **Save changes** reads the record, compares it with everything that this form sent, and updates it with the entity tag
  of that read. A change by someone else between the read and the update gives `412`, so it is not overwritten.
- The comparison applies the cleanup of the domain, such as trimmed text and rounded prices. `RepeatedCreateApiTests`
  checks it against the real API. A new create form implements `ICreatedRecord<TRequest>`, and also
  `IUpdatableRecord<TRequest>` when an update endpoint takes every value of the form.

The booking pages also decide by the code. `concurrency_conflict` means that another change was stored first, so the person
can send the same values again. Any other conflict of a booking is a rule that refuses it, so the page says what to check.

### Edits of stored records

The read of one tour, customer, public content entry or Catalog image returns a strong `ETag`, and a change of it
requires `If-Match`. See [Edits of tours and customers](bounded-contexts/Admin.md#edits-of-tours-and-customers),
[Edits of public content](bounded-contexts/Catalog.md#edits-of-public-content) and
[Changes by others](media-accessibility-review.md#changes-by-others) for the answers of the APIs. The contract
clients take the entity tag as an argument and return a `412` as an unexpected status.

The edit pages save through `RecordEdit<TRequest>` of `SharedKernel.HttpClients`. On `412` it reads the record again:

| What the API has | What the page does |
| --- | --- |
| The values that the form sends | Reports the edit as saved |
| Details that this page loaded or sent, for example when only a booking was added | Sends the edit once more with the new entity tag, without a message |
| Other details | Updates nothing, keeps the typed values, and shows the `ChangedRecordNotice` of `SharedKernel.Blazor` with a link to the current record |

The image review page shows the current description instead of a link, because a reviewed image leaves its queue.

`RecordEdit` uses the comparison of `IUpdatableRecord<TRequest>`, and `RepeatedCreate<TRequest>` saves its changes through it.

## Retained client inventory

Every retained HTTP client belongs to one family and one owner. Production APIs do not call each other over
ordinary HTTP; the architecture analyzer test project guards that rule.

| Family | Clients | Owner | Outcome handling |
| --- | --- | --- | --- |
| Admin command and query | `BookingsApiClient`, `CustomersApiClient`, `DocumentsApiClient`, `ToursApiClient`, `BookingPaymentsApiClient`, `PaymentAccountsApiClient`, `PaymentInstructionsApiClient`, `SubjectRequestApiClient`, `StaffDirectoryApiClient` | `ViajantesTurismo.Admin.Contracts.Http` | Shared `HttpOutcome` |
| Admin operations | `BrandingProjectionRecoveryApiClient`, `DispositionHistoryApiClient`, `DocumentMaintenanceApiClient`, `DocumentMaintenanceControlApiClient`, `MessagingControlApiClient`, `MessagingHealthApiClient` | `ViajantesTurismo.Admin.Contracts.Http` | Shared `HttpOutcome` |
| Catalog management and public | `CatalogToursApiClient`, `CatalogGalleryEditorApiClient`, `CatalogGalleryOperationsApiClient`, `CatalogInboxOperationsApiClient`, `CatalogPhotoCreditsApiClient`, `PublicCatalogApiClient`, `PublicContentApiClient` | `ViajantesTurismo.Catalog.Contracts.Http` | Shared `HttpOutcome` |
| Branding | SharedKernel `BrandingManagementClient` | `PandaBear.SharedKernel.Branding` | Shared `HttpOutcome`, ETag from the outcome |
| Media and document streams | Streaming members of the Admin and Catalog clients | Same projects as above | Owned async-disposable response; not wrapped in a buffered outcome |
| Identity provider | Keycloak token exchange in `KeycloakAudienceTokenExchangeHandler` | `ViajantesTurismo.Management.Web` | Not migrated: the identity library owns the token response and error model, and the handler is an HTTP pipeline step, not a contract client |
| AI text generation | `LiteLlmImageTextGenerator` registered in `ViajantesTurismo.Catalog.Infrastructure` | SharedKernel AI package | Not migrated: the provider client is library-owned and returns domain results, not caller-visible HTTP branches |

## Response outcome modeling

Use endpoint-specific outcome DTOs when callers need to branch on expected HTTP responses without learning raw HTTP parsing.
Outcome DTOs should:

- expose a small `Kind` enum for documented branches;
- include `StatusCode` when diagnostics, logs, or callers need the raw HTTP status;
- include stable contract data such as `Location` or validation errors only when the caller uses it;
- include a short diagnostic `Message` only for non-PII parser state, such as empty or malformed response body;
- avoid exposing raw response content, headers, route values, or transport implementation details.

Use exceptions for caller cancellation, programmer errors, and local content failures. Shared materialized JSON clients map
configured timeout, circuit-breaker, and HTTP transport failures to bounded outcomes because current Web callers need stable
fallback behavior. Do not replace streaming response ownership or unrelated HTTP errors with a generic result wrapper.

## Result-based client design note

Official .NET guidance supports typed clients registered through `IHttpClientFactory` as a DI-friendly place to configure
and interact with a backend. It also recommends either short-lived factory-created clients or long-lived clients with
`PooledConnectionLifetime` to avoid socket exhaustion and stale DNS. Contract clients should stay typed-client based and
let apps configure base addresses and resilience.

For AOT-safe JSON, use `System.Net.Http.Json` overloads that accept `JsonTypeInfo<T>` or `JsonSerializerContext`. The
reflection-based overloads carry trimming/dynamic-code warnings and do not belong in contract projects.

Recommended outcome shape:

- Return endpoint-specific outcome DTOs when callers must branch on expected HTTP responses, empty bodies, malformed JSON,
  validation problems, or fallback paths.
- Keep caller cancellation, programmer errors, and local upload-content failures as exceptions.
- Map configured timeout and transport failures only when current callers need explicit fallback outcomes.
- `AddApplicationDefaults` owns the outbound `HttpClient` pipeline of every host: the standard resilience handler,
  which never retries unsafe methods (POST, PUT, PATCH, DELETE, CONNECT), then one service-discovery handler, so each
  retry resolves the address again. Projects do not add resilience or service-discovery handlers themselves.
- A host that needs other resilience options sets `ServiceDefaultsOptions.ConfigureResilience` in its own
  `AddApplicationDefaults` call; it cannot turn retries of unsafe methods back on. Public Web uses it so a public
  catalog quota (429) answer is final.
- Put reusable outbound HTTP helpers, such as `DisableRetryOnTooManyRequests`, in `SharedKernel.HttpClients`.
- `ViajantesTurismo.ServiceDefaults` sets the choices shared by every host and keeps the SharedKernel resilience defaults.
- Add shared result/outcome adapters in `SharedKernel.HttpClients` or a focused `SharedKernel.Results.Http` package when the
  migration needs reusable parsing behavior across contract clients.

Diagnostics split:

- Contract clients log safe, structured fields for non-success outcome branches: API area, operation, status code, and
  outcome kind.
- Callers log user-flow context only when they add useful non-PII context.
- Contract clients do not log payloads, validation messages, or customer identifiers.

## Telemetry and logging expectations

Contract clients should emit telemetry only where it helps diagnose a stable contract outcome. Keep the signal bounded:

- activity source names belong to the owning contract assembly;
- activity names use stable operation names, not route templates or user-facing labels;
- tags use low-cardinality values such as API area, operation, HTTP method, HTTP status code, and outcome kind;
- warning logs are reserved for non-success branches returned as outcomes;
- callers add app-flow context only when it is non-PII and not already present on the contract outcome.

Never log or tag request bodies, response bodies, headers, bearer tokens, cookies, route parameters, customer fields,
validation message text, file names, or free-form user input. Prefer absence over redaction when the field is not required for
diagnosis.

Keep default HTTP instrumentation URL and header redaction enabled. Do not disable query-value redaction or opt into captured
request/response headers without a privacy review. If a handler needs scoped credentials or request context, keep that logic in
a transient delegating handler and do not cache `HttpContext`, scoped services, tokens, or user data inside pooled
`HttpMessageHandler` instances.

References:

- [Use the IHttpClientFactory - .NET](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory)
- [HttpClient guidelines for .NET](https://learn.microsoft.com/dotnet/fundamentals/networking/http/httpclient-guidelines)
- [Common `IHttpClientFactory` usage issues](https://learn.microsoft.com/dotnet/core/extensions/httpclient-factory-troubleshooting)
- [HttpContentJsonExtensions.ReadFromJsonAsync](https://learn.microsoft.com/dotnet/api/system.net.http.json.httpcontentjsonextensions.readfromjsonasync)
- [How to use source generation in System.Text.Json](https://learn.microsoft.com/dotnet/standard/serialization/system-text-json/source-generation)
- [Semantic conventions for HTTP spans](https://opentelemetry.io/docs/specs/semconv/http/http-spans/)
- [Compile-time logging source generation - .NET](https://learn.microsoft.com/dotnet/core/extensions/logging/source-generation)

## Contract client diagnostics fields

`CustomersApiClient.CreateCustomer` emits one safe diagnostics slice for non-success create outcomes:

- activity source: `ViajantesTurismo.Admin.Contracts.Clients`
- activity name: `customers.create`
- activity kind: `Client`
- tags: `viajantes.api_area`, `viajantes.operation`, `http.response.status_code`,
  `viajantes.customer_create.outcome`
- warning log fields: `StatusCode`, `OutcomeKind`

The log and tags intentionally omit response bodies, request bodies, headers, validation error text, customer fields, file
names, and route parameters.

## Contract client testing guidance

Test contract-owned clients at the HTTP seam they own:

- use fake `HttpMessageHandler` instances or in-memory test servers to return documented status codes and bodies;
- verify AOT-safe serialization paths by exercising the client implementation, not by duplicating JSON parsing in fakes;
- cover each documented outcome branch that callers rely on;
- verify safe diagnostics fields for non-success outcomes when logging or activities are part of the contract behavior;
- keep UI fallback, navigation, and user-message assertions in app or component tests.

Avoid fakes that reimplement HTTP parsing. App tests should fake the `I*ApiClient` interface by returning documented outcomes.

## Shared upload lifecycle

`SharedKernel.HttpClients.UploadOperationState` and `UploadOperationStatus` model a caller-owned upload
lifecycle. Customer import and Catalog image upload use the same state without depending on Blazor.
`ProgressStreamContent`, in the same package, supplies transport byte counts; the host connects those
reports to the state and owns rendering, cancellation sources, request execution, and server outcomes.

The state is mutable and not thread-safe. Marshal every read and mutation to the host's rendering or
synchronization context. Keep the operation identifier returned by `Begin` with each callback: stale
callbacks, canceled operations, and callbacks from before a reset cannot overwrite a new operation.
Retries require a canceled or failed operation. Reporting every declared byte transitions to server
processing; it does not indicate server success. `Complete` is valid only after that transition.
Reset clears displayed state without rewinding operation identifiers or canceling transport work.

The existing English announcements and ten-percent announcement cadence are preserved for accessible
presentation. They contain the display file name and must not be copied into logs or telemetry.
App-specific CSV mappings, file policies, routes, page rendering, and workflow decisions remain in the app.
