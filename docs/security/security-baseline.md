# Security baseline

## Browser security headers

Public Web and Management Web emit:

- `Content-Security-Policy`
- `X-Frame-Options: DENY`
- `Referrer-Policy: no-referrer`
- `X-Content-Type-Options: nosniff`
- `Permissions-Policy`

Management Web keeps `connect-src` to `'self'`. The Blazor Server circuit uses a WebSocket on the same host and
port as the page, which `'self'` covers; a browser that does not match WebSockets against `'self'` falls back to
long polling on the same origin. Its policy names no remote source: `img-src` admits the site and `data:` URIs used by
the site stylesheets. Management Web loads no stylesheet, script or image from another origin: it serves its own copy
of the `flag-icons` 7.0.0 stylesheet and flag images from `wwwroot/lib/flag-icons`
([provenance](../FOSS_COMPLIANCE.md#vendored-browser-assets)), catalog previews are proxied through the site and the
Branding page shows no logo image. A page that needs another origin must add it to the policy in
`ManagementWebSecurityHeaders`; architecture tests keep the policy and the Management Web markup, stylesheets and
scripts free of remote sources. Public Web keeps `connect-src` to `self`. Both browser clients reject inline
styles and scripts by default.

The policy is the same in every environment, and the browser refresh of `dotnet watch` works under it. With the
pinned .NET SDK 11.0.100 the refresh scripts load from `/_framework/` on the site and their WebSocket connects to
`/_framework/dotnet-browser-tools/connect` on the site; Management Web forwards it to the watcher at the loopback
address in `ASPNETCORE_AUTO_RELOAD_PROVIDER_ADDRESS`, which the browser never sees. That SDK no longer sets
`ASPNETCORE_AUTO_RELOAD_WS_ENDPOINT`, the separate port an SDK 10 watcher asks the browser to open, so Development
needs no extra connection source. A test keeps `connect-src` at `'self'` in Development, Staging and Production.

Browser tests prove the image and connection policies in Chromium on every run (`ContentSecurityPolicyBrowserTests`)
and in Firefox and WebKit on request (`ContentSecurityPolicyOtherEngineTests`): the circuit connects and answers a
click, a flag image loads from the site, and an image or WebSocket from another origin is refused, including the
content delivery network that served the flags before. CI installs only the Chromium
headless shell, so each Firefox or WebKit case is skipped unless `VT_BROWSER_ENGINES` names its engine. Install the
pinned builds after a build, then select the engines:

```bash
dotnet ci install-playwright --project tests/ViajantesTurismo.HostedTests/ViajantesTurismo.HostedTests.csproj \
  --browser firefox --browser webkit
VT_BROWSER_ENGINES=firefox,webkit dotnet test \
  --project tests/ViajantesTurismo.HostedTests/ViajantesTurismo.HostedTests.csproj \
  --filter-class '*ContentSecurityPolicyOtherEngineTests'
```

The install downloads about 200 MB. WebKit also needs the system libraries its installer names; on Ubuntu 26.04
these are `libevent-2.1-7t64`, `libavif16` and `libmanette-0.2-0`. A selected engine that cannot start fails its
tests.

A stylesheet or script loaded from another origin carries a subresource integrity hash and `crossorigin="anonymous"`;
an architecture test rejects markup without them.

## Management Web access

Management Web admits only an authenticated user who holds a staff role: `Admin`, `Operator`, `Reader` or
`OperationsScheduleController`. The fallback policy, the Blazor pages and the media preview apply it; pages and
endpoints narrow access further by role. A signed-in user without a staff role receives `403` and can still post
the antiforgery-protected sign-out. The layout shows a **Sign out** control on every page.

## CORS

API CORS policies deny cross-origin browser access by default. Environment-specific allowed origins are read
from `Security:Cors:AllowedOrigins`. Local development can configure the Public Web and Management Web origins;
production should list only deployed HTTPS origins.

## Rate limiting

Named policies separate endpoint risk:

- `catalog-public-read`: public Catalog API reads, sized for normal browsing.
- `catalog-mutation`: Catalog management writes and AI draft generation.
- `admin-mutation`: Admin API mutation baseline.
- `admin-import`: customer CSV import and commit endpoints.
- `management-login`: starting a Management Web sign-in, 60 per minute for one remote address by default. A
  deployment sets `Security:RateLimiting:SignIn:PermitsPerMinute` (1 to 6000) when many staff share one address;
  a value outside the range fails startup. An anonymous
  request to any other protected Management Web path is redirected to `/login` with a local `returnUrl`, so only
  that endpoint starts a sign-in at the identity provider. Signed-in staff, static assets and health checks are not
  limited.

Remote-IP policies depend on trusted forwarded-header configuration when an API runs behind a reverse proxy or
load balancer. Configure `Security:ForwardedHeaders:KnownProxies` or
`Security:ForwardedHeaders:KnownNetworks` for the trusted proxy hops before enabling production traffic through
that proxy; otherwise clients can share the proxy IP rate-limit bucket. Set
`Security:ForwardedHeaders:ForwardLimit` explicitly from the expected `X-Forwarded-For` proxy hop count when
traffic crosses multiple proxies; CIDR network entries do not imply a hop count.

The [public visitor deployment validation record](../operations/public-visitor-deployment-validation.md)
documents the intended topology and trusted hops, the visitor quotas that replicas share through Redis
and their process-local fallback, the local multi-replica evidence, and the remaining deployed topology and
effective-configuration evidence.

## Host header filtering

Admin API, Catalog API, Management Web and Public Web use the ASP.NET Core host filter, which answers `400` to a
request whose `Host` header is not in `AllowedHosts`. The same startup check runs in all four
(`RequireExplicitAllowedHosts` in `ViajantesTurismo.ServiceDefaults`); it has no rule for a particular service,
proxy or platform:

- In Development the check does not run and any host is accepted, so local orchestration and test hosts need no
  host list.
- In every other environment startup fails with an options validation error that names `AllowedHosts` when the
  setting is missing, empty or contains an entry that accepts every host (`*`, `0.0.0.0` or `[::]`).
- A deployment in which another component already validates the `Host` header may set
  `Security:HostFiltering:AllowAnyHost` to `true`. The service then starts with a host list that accepts every
  host. This is a recorded decision of that deployment, not a default.

What each service lists depends on how requests reach it:

- The filter runs before forwarded headers are applied, so it compares the `Host` header as it arrives at the
  service. When a reverse proxy keeps the original header, list the public host names. When the proxy replaces
  it, list the name the proxy sends.
- A service that other services call by an internal name lists that internal name.
- A health probe that addresses an instance by IP address sends that address as its `Host` header and gets `400`
  unless the probe sends a listed host name or the address is listed.
- Entries carry no port. `*.example.test` matches subdomains but not `example.test` itself.

References:

- [Host filtering with the Kestrel web server](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/host-filtering)
- [Kestrel security considerations](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/security-considerations)
- [Configure ASP.NET Core to work with proxy servers and load balancers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)

## Outbound provider endpoints

The AI text provider endpoint, `AI:ImageText:LiteLlm:Endpoint`, must be an absolute HTTPS URI because the provider key
travels to it. Plain HTTP is accepted only in Development. An invalid or non-HTTPS value fails Catalog startup with an
error that names the key and not the value. Without an endpoint the provider stays unconfigured.

## Sensitive data logging

Catalog EF sensitive data logging is development-gated. Production and non-development environments must not
enable sensitive EF logging. Application logs must not include Customer PII, national ID, health details,
full CSV file contents, import rows, tokens, or credentials.

## Customer import

Customer import accepts small CSV files only. Empty files, oversized files, and non-CSV uploads fail with a
generic ProblemDetails response. Multipart request limits include the max CSV size, a conflict-resolution field
budget, and multipart envelope headroom. Malware scanning is considered separately; see
[Upload and binary data guidelines](../UPLOAD_AND_BINARY_DATA_GUIDELINES.md) for the intake order and scan rules.

## Disposition history exports

The file that carries the document disposition history across a restore is authenticated. Each export
holds an HMAC-SHA-256 tag under a key the deployment supplies in `Documents:DispositionHistory:Signing`,
computed with `System.Security.Cryptography` and compared in fixed time. The replay refuses a file with
no tag, an unknown key identifier or a tag that does not verify, changes nothing and records the
rejection.

- The key is at least 32 bytes and comes from the deployment's secret store. It is not kept in the
  Admin database, so a database reader cannot forge a file and a restore cannot roll the key back.
- Outside Development the Admin API does not start without a valid key. There is no unsigned mode.
- The file records the key identifier only. Key material is never logged, and the options and key
  types state `[redacted]` in place of it.
- Rotation lists the previous key under `VerificationKeys`.
- The control stops a file forged or altered without the key. An Admin who can also read the secret is
  outside it; the second-member review of the replay summary covers that case as procedure.

See [Operator surface](../operations/document-retention-and-legal-hold.md#operator-surface).

## Recurring check

Run the pinned SharedKernel repository tool after candidate bootstrap and local tool restore:

```text
dotnet repo security baseline --root .
dotnet repo security scan --root . --output TestResults/security
```

The repository-owned `.config/security-baseline.json` declares required Markdown documents and text.
Documentation checks do not inspect source markers or prove runtime protection. Maintained security tests
verify headers, CORS, rate limits, import validation, protected routes, and environment-gated logging.
Dependency review and NuGet Audit retain their existing jobs and severity policy.

The scan command additionally runs Gitleaks on current files and writes redacted SARIF. The shared installer
pins Gitleaks `8.30.1` and verifies its archive against a committed SHA-256; this replaces the older `8.9.0`
binary and is a reviewed supply-chain change. Repository rules exclude generated build, package, and worktree
outputs while retaining source and tests. Git history scanning and Codex deep scans remain separate.

Exit codes: `0` success, `1` baseline violations or secret findings, `2` configuration/usage failure, and `3`
scanner execution/report failure or cancellation. Missing tools never pass. Raw scanner output is not
forwarded. Existing reports are not overwritten; retain previous evidence and use a fresh output directory.
PR, main, manual, and nightly security jobs run with read-only contents permission. SARIF publication remains
a separate write-scoped job restricted to trusted repository events. Fork and merge-queue scans do not
publish to code scanning with write credentials.
