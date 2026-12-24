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
pinned .NET SDK 11.0.101 the refresh scripts load from `/_framework/` on the site and their WebSocket connects to
`/_framework/dotnet-browser-tools/connect` on the site; Management Web forwards it to the watcher at the loopback
address in `ASPNETCORE_AUTO_RELOAD_PROVIDER_ADDRESS`, which the browser never sees. That SDK does not set
`ASPNETCORE_AUTO_RELOAD_WS_ENDPOINT`, a separate port for the browser to open, so Development needs no extra
connection source. A test keeps `connect-src` at `'self'` in Development, Staging and Production.

Browser tests prove the image and connection policies in Chromium on every run (`ContentSecurityPolicyBrowserTests`)
and in Firefox and WebKit on request (`ContentSecurityPolicyOtherEngineTests`): the circuit connects and answers a
click, a flag image loads from the site, and an image or WebSocket from another origin is refused, including the
content delivery network that served the flags before. CI installs only the Chromium
headless shell, so each Firefox or WebKit case is skipped unless `VT_BROWSER_ENGINES` names its engine. Install the
pinned builds after a build, then select the engines:

```bash
dotnet ci install-playwright --project tests/ViajantesTurismo.AppHost.Tests/ViajantesTurismo.AppHost.Tests.csproj \
  --browser firefox --browser webkit
VT_BROWSER_ENGINES=firefox,webkit dotnet test \
  --project tests/ViajantesTurismo.AppHost.Tests/ViajantesTurismo.AppHost.Tests.csproj \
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

Every route of Management Web, the Admin API and the Catalog API names a policy or allows anonymous access. A test per host
lists the routes that do neither. It excludes, with a reason, the OpenAPI document that the APIs map in Development and
the static file fallback that the framework adds to an unpublished build.

### Staff roles and two-person controls

Each member of the **Staff** directory has a role: `Admin`, `Operator` or `Reader`. These are the same role names that
the Admin API maps to permissions by default, and one list in the domain (`StaffRole`) defines them. A deployment can
[change the permissions of a role](../CONFIGURATION.md#role-to-permission-maps). Only an `Admin` can approve,
so only active Admins are approvers. The two-person controls for payments, document hold release and erasure approval
count active approvers and nobody else. Operators and Readers appear in the directory but never count toward the
control and never satisfy it.

The number of roles with members is not fixed. Each role has zero or more people, except `Admin`, which always has at
least one: the last active Admin cannot be deactivated, and an Operator or Reader can always be deactivated. As a
result:

- With one active Admin, that Admin completes every two-person control alone, however many Operators or Readers are
  registered. A one-person company needs nothing more. The decision records an approver count of one.
- With two or more active Admins, a different active Admin must take part. The Admin who created or requested the
  action cannot approve it, and a deactivated Admin cannot either.
- Deactivating an Admin changes the count immediately. The controls look only at the approvers active now, so an
  Admin can also bypass a control by deactivating the other Admin. The deactivation is audited in the staff directory
  audit, and the owner accepts this because the company runs with one Admin.

The initial member is an Admin and is registered when an Admin opens the **Staff** page or makes the first decision that
reads the count, not at sign-in. The audit field `ActiveStaffCount` and the `active staff count` that decisions record
mean the number of active approvers.

The directory cannot read a person's role at the identity provider, and only the provider grants the permissions to
approve. Two rules keep the two apart:

- Registering an Admin, or changing a member to Admin, needs the registering Admin to confirm that the person holds the
  Admin role at the identity provider. A request without the confirmation is a validation failure. Giving a role that
  cannot approve needs no confirmation.
- Every route that decides or manages a two-person control (payments, document holds, data-subject requests and the
  staff directory) also requires the caller to be an active Admin in the directory. A provider Admin who was never
  listed, or who was deactivated, receives `403` however many Admins are active. While the directory is empty, any
  Admin may act, so the first one can register as the initial member.

An Admin changes a member's role on the **Staff** page. The last active Admin cannot lose the Admin role, a role
change on an inactive Admin is refused, and every change is audited with the number of active approvers after it.

### Customer data by role

The Admin API separates reading a customer's name from reading the customer's personal data. `customer.read` admits a
caller to the customer list and to the customer choices of a booking form. `customer.sensitive.read` decides what
those two responses contain. With the built-in role map:

| Role | Customer list and choices | Customer record | Create, edit and import |
| ---- | ------------------------- | --------------- | ----------------------- |
| Admin | Names, email address, mobile number and nationality | Yes | Yes |
| Reader | Names, email address, mobile number and nationality | Yes | No |
| Operator | Names only | No | No |

A caller without `customer.sensitive.read` receives a masked response: the query reads names only from the store, so
the contact details never reach the process, and the list says so with `fieldsMasked`. The caller cannot sort the list
by a field that it cannot read, because the order would disclose it. The customer record, the import conflict lookup
and every write require the sensitive permission or the write permissions, so an Operator receives `403` for them.
Management Web hides the columns, the customer actions and the create and import buttons for a masked list.

## Browser session and API tokens

[ADR-049](../adr/20260711-provider-neutral-oidc-bff-authorization.md) decides the backend-for-frontend model. Its
mechanics:

- Management Web is a confidential authorization-code + PKCE client. Its session cookie is `__Host-` prefixed,
  `Secure`, `HttpOnly` and `SameSite=Lax`.
- Cookie tickets live in `security.management_cookie_tickets` without OIDC tokens. A random per-login session claim
  keys the encrypted delegated tokens in the same server-side store under a separate Data Protection purpose. The
  Data Protection key ring lives in `security.data_protection_keys`, and production startup requires
  `Authentication:DataProtection:CertificatePath` and `Authentication:DataProtection:CertificatePassword` to protect
  it at rest.
- Management requests `offline_access` and the Admin, Catalog and Branding API scopes, and Duende token management
  coordinates refresh. Cached source and exchanged tokens expire no later than the login session, and each exchanged
  token is bound to the fingerprint of the source token it came from.
- Sign-out persists a session-revocation fence or fails closed. Token and audience-cache eviction after the fence is
  best effort. Backend exchanges and sends share the fence, so sign-out waits for in-flight requests and later
  exchanges are refused.
- Each API bearer scheme validates the configured issuer, discovery metadata, signature and JWKS, the `RS256`
  algorithm, expiry with a bounded clock skew, and exactly one audience: `admin-api`, `catalog-api` or
  `branding-api`. Catalog.Api uses `CatalogBearer` for `catalog-api` routes and `BrandingBearer` for protected
  `branding-api` routes; no route accepts both.
- A missing or invalid identity returns `401`; a valid identity without the required permission returns `403`.
  Neither response discloses tokens, permissions or customer data. OpenAPI documents attach the bearer requirement
  and the `401`/`403` responses only to protected operations.
- Keycloak is the digest-pinned local and CI identity provider. The AppHost declares it only in run mode; publish
  mode has no local identity provider model.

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
- `management-login`: starting a Management Web sign-in, 60 per minute for one client by default. A
  deployment sets `Security:RateLimiting:SignIn:PermitsPerMinute` (1 to 6000) when many staff share one address;
  a value outside the range fails startup. An anonymous
  request to any other protected Management Web path is redirected to `/login` with a local `returnUrl`, so only
  that endpoint starts a sign-in at the identity provider. Signed-in staff, static assets and health checks are not
  limited.

Every policy above gives one client one allowance, and the client is the remote address the service resolves:

- an IPv4 address is one client, and an IPv4-mapped IPv6 address counts as that IPv4 address;
- IPv6 addresses with the same first 64 bits are one client, because a client that is assigned a prefix can use
  any address in it. Devices that share such a prefix share an allowance, as devices behind one IPv4 address do.
  The shared visitor quota keys follow the same rule, so the counts of IPv6 clients start again once when the
  replicas move to this rule.

### Client address trust

A policy keyed on the client address is only as good as the address the service sees. When another component
forwards requests to a service and the service does not trust it, every client appears with that component's
address and shares one allowance. The service cannot tell this apart from clients that connect directly, so the
deployment states which it is. Admin API, Catalog API, Management Web and Public Web run the same startup check
(`AddConfiguredTrustedForwardedHeaders` in `SharedKernel.AspNetCore`):

- In Development the check does not run; forwarded headers are accepted from loopback, which local orchestration
  and test hosts use.
- In every other environment startup fails with an options validation error that names the rate-limit policies
  of the service, until one of these is set:
    - `Security:ForwardedHeaders:KnownProxies` or `Security:ForwardedHeaders:KnownNetworks` lists the components
      that forward requests to the service; or
    - `Security:ForwardedHeaders:DirectClientConnections` is `true`, which states that clients connect to the
      service directly. It records the decision and does not change how forwarded headers are read.
- Set `Security:ForwardedHeaders:ForwardLimit` from the number of hops that append to `X-Forwarded-For` when
  requests cross more than one; a network entry does not imply a hop count.

Each service decides for the connections it receives. A service that only other services call lists those
callers or their network, or states direct connections when the callers do not forward a client address. The
build-time OpenAPI document generator serves no requests and states direct connections in its own settings file,
which is not published.

The [public visitor deployment validation record](../operations/public-visitor-deployment-validation.md)
documents the intended topology and trusted hops, the visitor quotas that replicas share through Redis
and their process-local fallback, the local multi-replica evidence, and the remaining deployed topology and
effective-configuration evidence.

## Host header filtering

Admin API, Catalog API, Management Web and Public Web use the ASP.NET Core host filter, which answers `400` to a
request whose `Host` header is not in `AllowedHosts`. The same startup check runs in all four
(`RequireExplicitAllowedHosts` in `SharedKernel.AspNetCore`); it has no rule for a particular service or
deployment:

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

## Service-to-service schemes

Management Web and Public Web address the APIs by service name with `https+http://`, which asks for an `https`
endpoint and, failing that, an `http` one. The shared service defaults decide which schemes a name may resolve
to:

- In Development every scheme is allowed, so local orchestration can use either endpoint.
- In every other environment only `https` is allowed unless the deployment lists schemes in
  `ServiceDefaults:AllowedServiceSchemes`. A missing or misnamed `https` endpoint then fails the request instead
  of sending it unencrypted.
- A deployment in which traffic between services is encrypted outside the application, and the services speak
  `http` to each other, lists both `https` and `http`. This is a recorded decision of that deployment, not a
  default.

The integration event workers, the database initializer and the database observability service use the same
defaults and call no service by name, so the setting does not affect them today.

## Health endpoint exposure

`/health` and `/alive` answer on every listener and for every host name by default, because whatever probes a
service reaches it the way clients do until the deployment says otherwise. Three optional settings narrow that;
none is set in the repository and nothing changes until a deployment sets one:

- `ServiceDefaults:HealthPorts` keeps the endpoints off the listener that clients use. Make the service listen
  on a second port that only probes can reach, list that port, and point every probe at it. The port is the one
  of the connection, so a client cannot choose it.
- `ServiceDefaults:HealthHosts` matches the `Host` header, which the client writes. It restricts the endpoints
  only where a component in front of the service fixes or filters that header.
- `ServiceDefaults:HealthCacheDuration` answers requests from one report for the given time, so the checks run
  at most once per duration and endpoint whatever the request rate.

Setting the port or the host list without moving the probes makes the probes fail. The host filter still applies
to these endpoints; see [host header filtering](#host-header-filtering).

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
  outside it. With one Admin no second-member review of the replay summary exists, so that residual risk is accepted
  until a second Admin is registered.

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
pins Gitleaks `8.30.1` and verifies its archive against a committed SHA-256. Repository rules exclude generated build, package, and worktree
outputs while retaining source and tests. Git history scanning and Codex deep scans remain separate.

Exit codes: `0` success, `1` baseline violations or secret findings, `2` configuration/usage failure, and `3`
scanner execution/report failure or cancellation. Missing tools never pass. Raw scanner output is not
forwarded. Existing reports are not overwritten; retain previous evidence and use a fresh output directory.
PR, main, manual, and nightly security jobs run with read-only contents permission. SARIF publication remains
a separate write-scoped job restricted to trusted repository events. Fork and merge-queue scans do not
publish to code scanning with write credentials.
