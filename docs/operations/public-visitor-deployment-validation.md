# Public visitor deployment validation

This record validates forwarded visitor identity and visitor isolation across frontend replicas.
It separates local composition evidence, which the repository can produce, from deployed evidence,
which needs the chosen hosting target. No production ingress addresses, networks, credentials, or
hosting configuration are inferred here.

The owner decisions of 29 November 2026 set the intended topology: production runs more than one
replica of each web app, the stack already runs Redis, and the hosting target is not chosen yet.
Every control also has to work for one person with only the Admin role.

## Intended topology

```text
visitor ─▶ ingress (TLS, appends X-Forwarded-For) ─▶ Public Web replicas (2 or more)
                                                         │  overwrite X-Forwarded-For with the resolved visitor
                                                         ▼
                                                    Catalog API (hosts Branding)
Public Web replicas and Catalog ─▶ Redis (shared visitor quotas; Management Web output cache)
```

| Hop | Trusted peer of the receiving service | `ForwardLimit` |
| --- | --- | --- |
| Ingress to Public Web | The ingress addresses or its narrowly scoped network, nothing else | Proxies that append to `X-Forwarded-For` before Public Web: 1 for one ingress, 2 with a CDN in front |
| Public Web to Catalog | The Public Web replicas' addresses or their private network | 1: Public Web overwrites the header with one entry |
| Ingress to Management Web | The ingress only; Management Web has no visitor quota | 1 for one ingress |

Count the proxies that actually append to the chain, including an endpoint proxy or service mesh.
Do not derive the depth from the number of replicas or allowlisted addresses. Configure each
service through `Security__ForwardedHeaders__KnownProxies__N`, `Security__ForwardedHeaders__KnownNetworks__N`
and `Security__ForwardedHeaders__ForwardLimit`. The values belong to the deployment, not to the
repository; the documentation-range addresses in the tests are illustrations, not recommendations.

The local Aspire model in `src/ViajantesTurismo.AppHost/AppHostResourceExtensions.cs` exposes Public
Web externally, references Catalog and the Redis `cache` resource from Public Web and Catalog, and waits
for their health. `Aspire:Replicas:PublicWeb` defaults to one and accepts a positive replica count.
Aspire's endpoint proxy balances TCP connections between local replicas; it is not production
ingress and provides no host failover. See
[Public Web replicas](../../src/ViajantesTurismo.AppHost/README.md#public-web-replicas).

The [production readiness record](production-readiness.md#deployment-and-promotion-model) says the first
production target has not been selected. The repository contains no deployed ingress manifest or
environment-specific trusted-hop inventory. Release Prep exports an Aspire resource model rather than
deploying a compute environment. Actual deployed peer addresses, ingress header behavior, network
isolation, replica routing, and effective runtime options therefore remain unverified.

## Forwarding boundaries

Public Web and Catalog call `AddConfiguredTrustedForwardedHeaders` and execute `UseForwardedHeaders`
before their rate limiters. Public Web's Catalog HTTP client uses the existing resolved-client
forwarding handler. It overwrites outgoing `X-Forwarded-For` with the resolved remote address instead
of copying the incoming header chain. Catalog independently resolves that outgoing header against its
own trusted peer configuration.

The owning service binds `Security:ForwardedHeaders:KnownProxies`, `KnownNetworks`, `ForwardLimit` and
`DirectClientConnections`. No environment-specific trust entries are committed in the AppHost or application
settings. The default local composition runs in Development and relies on framework loopback trust. In any
other environment each service refuses to start until its trusted peers are listed or
`DirectClientConnections` states that clients connect to it directly; see
[client address trust](../security/security-baseline.md#client-address-trust). Explicit trust entries replace the
loopback defaults. A network entry alone does not establish forwarding depth; configure a positive
`ForwardLimit` explicitly for each service's observed inbound chain. Public Web's ingress chain and
Catalog's service-to-service chain require separate accounting.

The middleware reads the chain from right to left and stops at the first untrusted address or when
`ForwardLimit` entries are consumed
([proxy and load balancer configuration](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer#forwarded-headers-middleware-options)).
A visitor can therefore prepend any addresses: they are never reached while the trusted hops are
counted correctly. Only proxy-controlled addresses or narrowly scoped proxy networks should enter the
allowlist. An edge must remove or overwrite untrusted incoming forwarding metadata before adding its
own evidence; an application allowlist cannot establish whether a deployed proxy does that.

## Shared visitor quotas

The ASP.NET Core rate limiter keeps its counters in each process, so N replicas allow N times the
configured limit
([rate limiting with multiple app instances](https://learn.microsoft.com/aspnet/core/performance/rate-limit#rate-limiting-with-multiple-app-instances)).
The two visitor partitions now count in Redis instead:

| Policy | Host | Allowance per resolved visitor | Store | When Redis does not answer |
| --- | --- | --- | --- | --- |
| `public-web-read` | Public Web | 120 per minute | Shared across replicas | Each process's own allowance |
| `catalog-public-read` | Catalog | 240 per minute | Shared across replicas | Each process's own allowance |
| `branding-public-read`, `catalog-mutation`, `branding-mutation` | Catalog | 60, 20, 20 per minute and peer | Process-local | Not affected |
| `admin-mutation`, `admin-import` | Admin API | 300, 5 per minute and peer | Process-local | Not affected |

The mutation and import limits stay process-local. Only the Admin role reaches them, Admin API and
Catalog run one process each, and a single Admin is far below their limits. Branding public reads
come from Public Web without a forwarded visitor address, so that limit applies per Public Web peer
and is unchanged here.

The mechanism comes from SharedKernel: `PandaBear.SharedKernel.AspNetCore.RateLimiting` holds the store seam
(`ISharedFixedWindowStore`), the partition limiter, the policy helper and their telemetry, and
`PandaBear.SharedKernel.AspNetCore.RateLimiting.Redis` holds the Redis store. The application keeps its policy
names, limits, routes, key prefix and degraded-mode decision:

- `AddSharedRateLimitStore("cache")` in `ViajantesTurismo.ServiceDefaults.RateLimiting` calls SharedKernel's
  `AddRedisSharedFixedWindowStore` with the key prefix `vt:rate-limit:`. It registers the Redis store when the
  `cache` connection string exists; without it, as in the Admin profile, each process enforces its allowance
  alone and `SharedKernel.AspNetCore.RateLimiting/4401` says so once per policy (a warning outside Development).
- `AddSharedRemoteIpFixedWindowPolicy` from `SharedKernel.AspNetCore.RateLimiting` partitions by the resolved
  remote address, as `AddRemoteIpFixedWindowPolicy` does. IPv4-mapped IPv6 addresses count as IPv4, and IPv6
  addresses with the same first 64 bits are one visitor with one key.
- One Lua script per decision runs `INCRBY` and gives a new key its window with `PEXPIRE`, so Redis
  serializes increments from every replica. A refused decision reports `Retry-After` from the key's
  remaining time. This is the fixed-window pattern of the
  [RedisRateLimiting](https://github.com/cristipufu/aspnetcore-redis-rate-limiting) library. The store uses
  StackExchange.Redis 2.13.17, the client version the stack already resolves.
- Keys are `vt:rate-limit:{policy}:{digest}`, where the digest is the first 128 bits of the SHA-256 of
  the address. They expire with their window. An unsalted digest of an IPv4 address can be reversed by
  enumeration, so the keys are pseudonymous, not anonymous; keep Redis private to the application.

### Degraded behavior

Both shared policies fail open to the process-local allowance: a public read is never refused only
because Redis is down, and each replica still limits a visitor to the configured allowance. The store
opens its own Redis connection with `AbortOnConnectFail = false`, `BacklogPolicy.FailFast` and no health
check, so a Redis outage does not take every replica out of readiness. A decision waits at most 250 ms for
Redis, including the store's first connection. Each fallback decision is counted in
`sharedkernel.aspnetcore.rate_limit.shared_store.fallbacks`, tagged with `sharedkernel.aspnetcore.rate_limit.policy`
([HTTP, Auth and UI Failures](../../observability/grafana/dashboards/http-platform.json)). The outage is
logged once when it starts (`SharedKernel.AspNetCore.RateLimiting/4402`, with the policy and the error's full
type name) and once when Redis answers again (`SharedKernel.AspNetCore.RateLimiting/4403`). The
[cache runbook](production-readiness.md#cache-unavailable) covers the operator steps.

During an outage the effective limit is the configured one multiplied by the replica count, as before
this change. A fail-closed choice was rejected: it would turn a Redis outage into a public site outage.

## Local HTTP composition checks

`PublicCatalogDeploymentTrustTests` starts real Public Web and Catalog application pipelines with
test stores and TestServer transports. Several frontend hosts share one or more Catalog hosts and,
where a case says so, one in-memory quota store that stands in for Redis. Its addresses belong to
documentation-only ranges and model explicit test topologies, not deployment configuration
recommendations.

The checks exercise:

- Two trusted ingress hops with `ForwardLimit = 2`, using both proxy-address and CIDR allowlists.
  Catalog separately trusts its test frontend peer with `ForwardLimit = 1`.
- A changing forged leftmost address that cannot mint new visitor allowances or consume an unrelated
  visitor's allowance. The CIDR case deliberately keeps additional candidate addresses inside the
  trusted range so the configured forwarding depth is observable.
- An untrusted intermediate hop that stops traversal even when the configured limit would allow
  another hop.
- One visitor exhausting the Catalog allowance through two frontends, then receiving the expected
  backend-quota outcome through a third frontend while another visitor retains access.
- Without a shared store, frontend admission exhaustion on one frontend while another frontend still
  admits the same visitor: the process-local boundary.
- With a shared store, one visitor spending the Public Web allowance through two frontends behind a
  trusted proxy with forged leftmost entries, then receiving 429 with `Retry-After` and `no-store` on a
  third frontend while another visitor is admitted there.
- With a shared store, one visitor spending the Catalog public-read allowance across two Catalog
  replicas, then receiving 429 on a third while another caller is admitted.
- With an unavailable store, each frontend enforcing its own allowance and still serving public reads.

`SharedRateLimitStoreRegistrationTests` cover the application registration: the missing-store case, the
absent Redis health check, and an unreachable Redis that fails fast as unavailable. SharedKernel's own
tests cover the limiter, `Retry-After`, fallback counting and logging, and recovery.

The existing `PublicCatalogProxyRateLimitTests` additionally cover direct untrusted Catalog callers,
forged incoming forwarding chains, IPv4-mapped IPv6 identity, unaffected pages and sitemap, a normal
70-image gallery, uncached admission rejections, health and robots endpoints, and quota responses that
do not trigger shared retries or circuit-breaker failures. `ForwardedHeadersHostTests` covers HTTPS
scheme handling from trusted and untrusted peers. `CatalogApiSecurityBaselineTests` checks configured
trusted entries, forwarding limits, and invalid configuration rejection.

Reproduce the focused runs with:

```bash
dotnet test --project tests/ViajantesTurismo.Catalog.Api.Tests.Api/ViajantesTurismo.Catalog.Api.Tests.Api.csproj \
    --filter-class ViajantesTurismo.Catalog.Api.Tests.Api.PublicCatalogDeploymentTrustTests \
    ViajantesTurismo.Catalog.Api.Tests.Api.PublicCatalogProxyRateLimitTests \
    ViajantesTurismo.Catalog.Api.Tests.Api.CatalogApiSecurityBaselineTests
dotnet test --project tests/ViajantesTurismo.ServiceDefaults.Tests.Integration/ViajantesTurismo.ServiceDefaults.Tests.Integration.csproj \
    --filter-namespace ViajantesTurismo.ServiceDefaults.Tests.Integration.RateLimiting
dotnet test --project tests/ViajantesTurismo.Public.WebTests/ViajantesTurismo.Public.WebTests.csproj \
    --filter-class ViajantesTurismo.Public.WebTests.ForwardedHeadersHostTests
```

## Hosted two-replica check

`PublicVisitorReplicaQuotaTests` runs on the shared `system` stack of the Hosted tests. Its Public Web process
and a second Public Web replica that the test starts in its own process use the stack's Redis database and
Catalog API, as two deployed replicas would. The test stands in for the ingress: it reaches both replicas
from loopback, which Public Web trusts by default with a forwarding depth of one, and appends the visitor
address and `X-Forwarded-Proto: https`. Requests alternate between the replicas. Visitor addresses are new
per run, so the test owns its quota entries; each stack uses its own Redis logical database.
`SharedRateLimitStoreRedisTests` checks the store that the application registers from two hosts: 100
concurrent increments are counted exactly once, a window starts again after it expires, and counts live
under the `vt:rate-limit:` prefix with their window as expiry. Each store connects on its first decision
and that connection counts toward the 250 ms budget, so the tests wait until both stores answer first.

The stack does not use Aspire replicas. The pinned SharedKernel test application now stops a stack with
`Aspire:Replicas:PublicWeb=2`, but the endpoint proxy chooses the replica of each connection, so the test
could not send a request to a chosen replica. A run whose requests all reached one replica would still pass
the shared allowance check, and two replicas on the shared `system` stack would run a second Public Web
process for every System test. The in-process replica keeps both replicas addressable.

Observed on 29 November 2026 with isolated Podman runs:

| Run | 240 requests of one visitor | Spoofed `203.0.113.7, <visitor>` | Another visitor |
| --- | --- | --- | --- |
| Base `99d28c7b`, two Aspire replicas, process-local quotas | 239 admitted | Not reached | Not reached |
| Shared Redis quotas, two Aspire replicas | 120 admitted, then 120 refused with 429 | 429 with `Retry-After` | Admitted on both replicas |
| Shared Redis quotas, stack process and in-process replica | 120 admitted, then 120 refused with 429 | 429 with `Retry-After` | Admitted on both replicas |

In the Aspire-replica runs the endpoint proxy balanced one TCP connection per request across the
replicas; both runs reached their assertions and then hung in teardown as described above. The final
run, with the committed test, passed its three cases (the replica check and both script checks) and
stopped cleanly in 51 seconds.

Run the check with the isolated Podman instructions in the
[Hosted tests README](../../tests/ViajantesTurismo.HostedTests/README.md#isolated-local-podman-validation)
and `--filter-class '*PublicVisitorReplicaQuotaTests' --filter-class '*SharedRateLimitStoreRedisTests'`.

This is local composition evidence. Both replicas run on one machine, the client stands in for the
ingress, and Redis is a single local container.

## Remaining deployment evidence

No deployment-specific acceptance is claimed until the hosting target exists. Retain a private,
sanitized record of:

1. The actual request path from ingress through Public Web to Catalog, peer ownership, and which hop
   overwrites or appends each forwarding header, including any CDN or mesh.
2. The effective trusted proxy and network entries and the explicit forwarding depth for Public Web,
   Management Web and Catalog, checked against that path; backend and Redis reachability restricted to
   the intended callers.
3. Read-only spoofing checks and normal requests from independent test clients routed across every
   frontend replica, with quota outcomes correlated without retaining client identifiers.
4. The deployed Redis: private network access, authentication and TLS as the platform provides them,
   eviction policy (quota keys must not be evicted early under memory pressure), latency between
   replicas and Redis, and failover behavior. Confirm that a Redis restart or failover produces
   fallback signals and recovery rather than readiness failures.
5. Health, normal browsing, and unrelated HTTP resilience outcomes during the quota exercise, plus
   the Catalog replica count. Catalog still needs cross-instance cache invalidation before it runs more
   than one replica; its public-read quota is ready for that.

Account access, deployment changes, and any infrastructure ownership decisions remain external operator
actions.

## Tour retirement and response caches

Catalog commits a public withdrawal marker and queues confirmation in the same transaction.
Retirement-sensitive Catalog tour list and detail responses use `no-store`. Public Web also
returns `no-store` on its home page, tour list and detail pages, gallery, sitemap, and
visibility-checked rendition proxy. These routes cannot repopulate caches with earlier tour
visibility. Catalog media lookup still requires a visible linked tour. A rendition shared with
another live tour remains available, and independently versioned assets keep their existing
immutable caching policy.

For a future upgrade from the earlier cache policy, drain old Catalog API and Public Web replicas
and their in-flight responses. Purge the corresponding route entries at reverse proxies and CDNs
before enabling the retirement workflow. Confirm that intermediaries honor `no-store` and do not
serve previously cached tours. The application cannot purge entries stored outside its hosts.
