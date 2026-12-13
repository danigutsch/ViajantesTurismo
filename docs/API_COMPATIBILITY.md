# API compatibility gates

This repository protects Admin, Catalog, and Branding HTTP contracts through canonical OpenAPI
artifacts and contract tests. SharedKernel package APIs, public API baselines, package validation,
and release policy belong to the [standalone library](https://github.com/danigutsch/PandaBear.SharedKernel).
See its [release policy](https://github.com/danigutsch/PandaBear.SharedKernel/blob/f5975b60601e245bda6bb8e45559d8ce3a24a8e0/docs/release-policy.md)
for library checks; do not run source-level library validation from this application checkout.

## Release phase policy

| Phase | HTTP compatibility expectation |
| --- | --- |
| Alpha / `0.y.z` / `-alpha` | Evolve current contracts directly. Do not retain legacy implementations or add parallel endpoints solely for backward compatibility. Document significant consumer-visible breaks. |
| Beta / `-beta` | Incompatible changes require a new API version and deprecation of the previous route. |
| Release candidate / `-rc` | Treat the API as final except for critical fixes; block incompatible changes. |
| Stable / `>=1.0.0` | Use a new HTTP API version for incompatible changes. Deprecate first when practical. |

## Local checks

Follow the [SharedKernel consumption workflow](sharedkernel/development.md#adopt-a-library-change)
to bootstrap immutable pinned artifacts, validate application behavior, and record compatibility
against both committed repository revisions. Library CI owns package API validation; application CI
owns consumer builds, tests, and HTTP contract checks.

## Breaking-change marker

Document significant consumer-visible breaks, caller impact, and any required data migration in the
same change. A Conventional Commit breaking marker does not waive HTTP compatibility from beta onward.
Library package breaking markers and release exceptions are governed in the standalone library.

## C# union response evaluation

Keep PandaBear `Result<T>` for application outcomes and preserve the current HTTP status,
`ProblemDetails`, and typed-result contracts. A C# union is useful when one response body
intentionally supports a closed set of shapes under the same status. The language provides
case conversions and exhaustive matching. Route policy, HTTP status, media type, and the
problem response still belong to the endpoint.
[C# unions](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/builtin-types/union) ·
[Minimal API responses](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/responses?view=aspnetcore-11.0)

A disposable ASP.NET Core app using SDK 11.0.100 and OpenAPI 11.0.0 returned a two-case
union with HTTP 200 and an OpenAPI component using `anyOf`. Its source-generated JSON context
read the pending case using a structural classifier and distinct property names. The typed
HTTP result comparison returned HTTP 404 and described separate 200 and 404 responses.
Omitting the pending case from the union switch failed compilation with `CS8509` under
warnings-as-errors. Case-based assertions can make internal consumers easier to read.
[System.Text.Json union serialization](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/union-types) ·
[ASP.NET Core union support](https://learn.microsoft.com/en-us/aspnet/core/release-notes/aspnetcore-11?view=aspnetcore-11.0)

A route that replaces separate status responses with an `anyOf` body changes both its OpenAPI
shape and its clients' error handling. For an intentional same-status union, prove each case's
wire representation, ambiguous input behavior, generated client mappings, and any applicable
trimming or NativeAOT behavior. Refresh the affected artifacts and run the existing consumer
contract tests before adopting it in a public response. The current outcomes stay on their
established contracts.

## Admin resource links

Successful Admin customer, booking, and tour page, detail, and create responses include navigation
in each resource's `links` array. Collection reads return a page with `items` and paging metadata.
Booking histories by tour or customer also return pages. Each link has `rel`, `href`, and `method`
fields. The `self` relation identifies the detail route and `collection` identifies the first
unfiltered page at the resource's `/page` endpoint. Both use `GET` and their addresses are
relative to the API origin. On creation, `Location` matches the `self` address exactly.

Admin typed clients expose the optional `Links` property. Consumers can follow discovered links
with the same authorization as a direct API call and use the returned paging metadata to move
through a collection.

## OpenAPI snapshots

The Admin, Catalog, and Branding contract tests read the committed OpenAPI artifacts and compare them
with generated documents. Regenerate the committed artifacts intentionally when HTTP contracts change:

After a locked restore, `dotnet ci openapi` builds the `admin`, `branding`, and `catalog` targets of
`.config/sharedkernel-ci.json` in order with a minimal child environment. Trusted generation omits JWT/OIDC
registration while retaining authorization metadata for the generated Bearer security documents. Normal
application runs remain fail-closed when authentication configuration is missing.

```bash
dotnet ci openapi refresh
```

ADR-040 keeps the `branding` target and the Branding-owned canonical artifact paths stable while
Catalog.Api hosts the module. Generation is Catalog-hosted and Branding-only. Preserve `branding`, `public-branding`, and Branding-only `v1` artifacts;
do not replace them with Catalog-owned or mixed-route snapshots.

The Management Branding optimistic-concurrency change keeps the route and full-state PUT but adds
`SourceEpoch`, `SourceRevision`, strong `ETag`/`If-Match`, 400 malformed syntax, 412 false
precondition, and 428 missing precondition metadata. OpenAPI descriptions preserve RFC 9110 list,
weak-tag strong-comparison, and existing-singleton `*` semantics. Refresh canonical Branding artifacts
and typed clients together. Management `GET` owns the response `ETag`; normalized successful `PUT`
omits it and clients refresh through `GET`, replacing document, epoch, revision, and validator as one
editor state. Clients expose precondition failure as an outcome and never auto-retry it; an interleaving
writer between `PUT` and `GET` must be surfaced through the later representation.

Then run:

```bash
dotnet test --project tests/ViajantesTurismo.Admin.Api.Tests.Contract/ViajantesTurismo.Admin.Api.Tests.Contract.csproj --filter-class "*OpenApi*"
dotnet test --project tests/ViajantesTurismo.Catalog.Api.Tests.Contract/ViajantesTurismo.Catalog.Api.Tests.Contract.csproj --filter-class "*OpenApi*"
dotnet test --project tests/ViajantesTurismo.Branding.Contracts.Http.Tests.Contract/ViajantesTurismo.Branding.Contracts.Http.Tests.Contract.csproj --filter-class "*OpenApi*"
```
