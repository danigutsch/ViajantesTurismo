# ViajantesTurismo.AppHost

.NET Aspire orchestration host for the local ViajantesTurismo stack.

## Purpose

`ViajantesTurismo.AppHost` is the repository's code-first Aspire model. It declares local
infrastructure, service relationships, health checks, startup order, and opt-in developer tooling.

Keep application behavior out of this project. Business rules belong in the domain/application
projects, and reusable service defaults belong in `ViajantesTurismo.ServiceDefaults`.

## Current resource graph

The [generated runtime wiring map](../../docs/architecture/runtime-wiring-and-deployment.md) is the
current source-derived inventory of infrastructure, application services, references, and startup
dependencies declared by `AppHostComposition.cs`. Keep conceptual operating guidance here; do not
duplicate the volatile resource list or dependency graph.

### Optional Developer Tooling

- **admin-performance-smoke**: opt-in k6 smoke scenario resource, a container pinned by tag and digest that starts only on
  request; enabled only when `VT_ASPIRE_ENABLE_PERFORMANCE_TESTS=1` is set before AppHost starts
- **Grafana LGTM observability stack**: opt-in local telemetry backend; enabled only when
  `ASPIRE_ENABLE_OBSERVABILITY_STACK=1` is set before AppHost starts
- **Umami web analytics**: opt-in self-hosted Umami with a PostgreSQL server of its own, both with the session lifetime and
  no volume, so each run starts from an empty Umami; enabled only in the `Full` profile when
  `Aspire:Features:WebAnalytics=true` is configured. Public Web then receives `ConnectionStrings__umami` for the website
  `umami-public-website`. See [Public Web](../ViajantesTurismo.Public.Web/README.md#privacy-and-consent).

## Resource Names

Application resource names come from `ResourceNames` in `src/ViajantesTurismo.Resources`. The
optional Grafana LGTM stack uses defaults from `SharedKernel.Aspire.Hosting.Grafana`. Do not
hardcode resource name strings in AppHost orchestration code.

## Container Images

Infrastructure and companion tooling images are pinned by tag and digest to keep local runs
reproducible. The Keycloak, PgWeb and RedisInsight pins live in `AppHostResourceExtensions.cs`. The PostgreSQL and
Redis pins (`PostgresContainerImageTags`, `RedisContainerImageTags`) come from the `SharedKernel.Aspire.Hosting` package, and
the ClamAV, OpenTelemetry Collector, optional Umami and optional Grafana LGTM stack pins come from their SharedKernel hosting
packages, so the local wiring can be reused by AppHosts without putting exporter choices into runtime observability packages.

Do not commit placeholder digests. `WithImageSHA256(...)` must contain the verified 64-character
digest without the `sha256:` prefix. The `SKASPIRE001` code fix may temporarily insert uncompilable
placeholders to make the missing value obvious; replace them with verified registry values before the
code builds or before committing.

| Resource | Source tag used for pin | Digest |
| --- | --- | --- |
| PostgreSQL | `docker.io/library/postgres:18.4` | `sha256:4aabea78cf39b90e834caf3af7d602a18565f6fe2508705c8d01aa63245c2e20` |
| PgWeb | `docker.io/sosedoff/pgweb:0.17.0` | `sha256:a5256d416e2e8b92d69a4459058e3eca33a9f075d8325491644411d0bc3bd70b` |
| Redis | `docker.io/library/redis:8.8` | `sha256:2838d5524559494f6f1cd66e97e76b200d64a633a8614200620755ed395daf32` |
| RedisInsight | `docker.io/redis/redisinsight:3.6` | `sha256:aa21bbd198455b4ad964f76782db951155aa0d712321f599972d1525f031f0e6` |
| Keycloak | `quay.io/keycloak/keycloak:26.7.0` | `sha256:2eb3cd316835c990e69e26ade292ffa78f6fb0db7d5fc6377463c162e1979ac0` |
| ClamAV | `docker.io/clamav/clamav:1.5` | `sha256:6f4a9e7d616ffc8d1070200fe35ac860735fdd522161a1043f94856e6ee13c28` |
| Umami | `docker.umami.is/umami-software/umami:3.4.1` | `sha256:e69d1a7932e9dab0fc523edc7be1f3a53f3c261f57856fc2167ae74a8fc022e8` |
| OpenTelemetry Collector | `docker.io/otel/opentelemetry-collector-contrib:0.130.1` | `sha256:9c247564e65ca19f97d891cca19a1a8d291ce631b890885b44e3503c5fdb3895` |
| Grafana | `docker.io/grafana/grafana:12.0.2` | `sha256:b5b59bfc7561634c2d7b136c4543d702ebcc94a3da477f21ff26f89ffd4214fa` |
| Loki | `docker.io/grafana/loki:3.5.1` | `sha256:a74594532eec4cc313401beedc4dd2708c43674c032084b1aeb87c14a5be1745` |
| Tempo | `docker.io/grafana/tempo:2.8.1` | `sha256:bc9245fe3da4e63dc4c6862d9c2dad9bcd8be13d0ba4f7705fa6acda4c904d0e` |
| Prometheus | `docker.io/prom/prometheus:v3.5.0` | `sha256:63805ebb8d2b3920190daf1cb14a60871b16fd38bed42b857a3182bc621f4996` |

## Release publish integration points

The AppHost must not calculate application versions. Release workflows calculate versions with
`dotnet release calculate`, then pass the computed values into Aspire publish
steps as configuration, environment variables, or MSBuild properties.
Release workflow context lives in [`docs/ci/supplemental-workflows.md`](../../docs/ci/supplemental-workflows.md).

### Execution mode

Use Aspire's `builder.ExecutionContext.IsRunMode` and `IsPublishMode` to choose resources that
exist only for local orchestration. Do not infer the execution mode from a release workflow
configuration value. `VT_ASPIRE_CONTAINER_IMAGE_TAG` supplies container metadata during publish; it
does not decide whether the AppHost is running locally or publishing a deployment model.

Keycloak and its HTTP development authority are run-mode-only resources. `aspire publish` omits
them entirely. Published Management Web must receive deployment-provided OIDC authority, issuer,
client ID, and client-secret configuration. Management Web always exchanges tokens, so its identity
provider must expose a Keycloak-compatible RFC 8693 token endpoint. API bearer validation and
authorization remain provider-neutral.

The deployment contract is the set of `Authentication__*` variables listed in
[`docs/CONFIGURATION.md`](../../docs/CONFIGURATION.md). Supply the HTTPS authority and issuer to the
APIs and Management Web, and the client ID and client secret to Management Web. The AppHost supplies
the required token-exchange settings in both execution modes. It supplies the local client ID,
generated secret parameter, authority, issuer, and HTTP-authority opt-in only during a run.
The publish-mode AppHost tests exercise this split with local conformance overrides set.

Standard for local-only resources:

- Gate the resource on `builder.ExecutionContext.IsRunMode` inside one helper that returns `null` in
  publish mode, as `AddRunModeIdentityProvider` does. Do not branch at each call site.
- Pass the optional resource to consumers as a nullable argument and add its references and
  environment variables only when it is present.
- Create local credentials with `AddGeneratedSecret` inside the same
  run-mode gate, so publish mode declares no parameter for them. Published services receive their
  required credentials from their deployment environment. Fix a development value only for a password a
  person types into one of our apps; see
  [Fixed local development credentials](#fixed-local-development-credentials).
- Cover each local-only resource with a publish-mode model test that proves it is absent and a
  run-mode test that proves it is present.

### Resource modes

The default run uses the Full product profile. The hosted test fixture explicitly selects System
for both web applications or Admin for integration tests that need only the Admin and Catalog API
surfaces. The default publish exports the Full product graph with developer tools disabled.
The AppHost owns the product profiles and resource composition, because they name this application's surfaces and
test profiles. Developer companions start only for the Full profile in run mode; Aspire's execution context, not a
custom flag, separates run from publish. Readiness and exposure come from the Aspire endpoint, health,
service-reference and completion annotations.
Run mode starts every project in Development, so the database initializer also seeds the synthetic
Admin data. The published model leaves the environment to the deployment.

`AddDatabaseInitializer` declares the EF Core migrations of every context with `WithEFMigrations` from
`PandaBear.SharedKernel.Aspire.Hosting.EntityFrameworkCore`. Run mode applies them before the database initializer starts; the
dashboard shows each as a child of the initializer, with commands to add, list or reset migrations.
Publish mode applies nothing and writes a migration bundle and an idempotent SQL script per context to
`efmigrations/` in the output folder:

```bash
dotnet tool run aspire publish --output-path artifacts/aspire/publish
```

| Resource | Full run | System tests | Admin tests | Default publish |
| --- | --- | --- | --- | --- |
| Admin API, Catalog API, Admin Integration Event Worker | Internal | Internal | Internal | Internal |
| EF Core migrations | Applied before the database initializer | Same | Same | One bundle and one SQL script per context |
| Database initializer | Runs before dependent projects | Same | Same | Included in the model |
| Admin, Catalog, and security databases | Local PostgreSQL or configured connections | Fixture PostgreSQL | Fixture PostgreSQL | PostgreSQL model or configured connections |
| Catalog Integration Event Worker | Internal | Internal | Excluded | Internal |
| Management Web and Public Web | External HTTP endpoints | External HTTP endpoints on the fixture | Excluded | External HTTP endpoints in the model |
| Redis cache | Local container or configured connection | Fixture Redis | Excluded | Redis model or configured connection |
| SeaweedFS | Local container or configured endpoint | Fixture SeaweedFS | Configured endpoint only | SeaweedFS model or configured endpoint |
| ClamAV | Private TCP or configured scanner | Fixture scanner | Fixture scanner | Private TCP model or configured scanner |
| Keycloak and local conformance/admin/k6 credential parameters | Local OIDC, with an external authority override | Fixture authority | Fixture authority | Excluded |
| Management Web OIDC client ID and generated secret parameter | Local client settings | Fixture client settings | Parameter available to local Keycloak | Deployment-managed |
| OpenTelemetry Collector gateway | Local gateway or configured OTLP endpoint | Fixture OTLP endpoint | Fixture OTLP endpoint | Configure a deployment collector |
| PgWeb and RedisInsight | Local companions when their servers are local | Excluded | Excluded | Excluded |
| Grafana, Loki, Tempo, and Prometheus | Opt-in local backends | Excluded | Excluded | Excluded |
| PostgreSQL server metrics and its read-only credential parameters | Opt-in local Collector overlay | Excluded | Excluded | Excluded |
| Database observability and its index-health connection parameters | Opt-in worker for local PostgreSQL | Excluded | Excluded | Excluded |
| Admin k6 smoke | Opt-in with local Keycloak | Excluded | Excluded | Excluded |

The hosted test fixture owns and reuses its infrastructure containers. It supplies explicit
connections and bounded health waits to each test stack. Local PostgreSQL, Redis, and SeaweedFS
persistence is opt-in. The local ClamAV definitions cache has its own volume. See [Local data](#local-data)
and [Local malware scanning](#local-malware-scanning) for the lifetime and reset rules. HTTP projects
declare `/health`. The private scanner uses its TCP health check, and database-dependent services
wait for migration completion. The publish model is the input to a deployment platform that supplies
network exposure, secrets, volumes, and the production telemetry destination.

The AppHost uses `Microsoft.NET.Sdk`, `Aspire.Hosting.AppHost`, and `Aspire.Hosting.Dotnet`.
Resource paths in `AddDotnetProject` control orchestration. The AppHost project references
preserve build order. The pinned CLI provides the dashboard and orchestrator.
[Aspire AppHost configuration](https://aspire.dev/get-started/aspire-sdk/)

Aspire 17 exposes the following release model APIs.

- `PublishAsDockerFile(...)` on project resources that should be built as application containers
  during `aspire publish`. This is enabled only when `VT_ASPIRE_CONTAINER_IMAGE_TAG` is supplied.
- `WithImageTag(...)` on the generated container resource to apply the computed container image tag.
- `WithImageRegistry(...)` when a release workflow supplies the target registry.
- `WithImagePushOptions(...)` when publishing needs explicit registry push behavior.
- `WithManifestPublishingCallback(...)` only for deployment metadata that Aspire does not already
  model through container image annotations or resource environment variables.

Container tags for application resources use the versioning tool's `package_version` output. Release
Prep passes these values while exporting the resource model with `aspire do publish-manifest`; it does
not build deployment images or prove deployment readiness. A future deployment workflow must configure
a compute environment and pass the same computed values into deployment builds so assemblies carry
`InformationalVersion`, which shared diagnostics emit as OpenTelemetry `service.version` and in
startup logs. Source SHA and other traceability values are passed as
deployment metadata environment variables (`VT_DEPLOYMENT_VERSION`, `VT_SOURCE_REVISION`), not in the
container tag. Infrastructure image tags and SHA-256 digests remain pinned independently and must not
be replaced with application release versions.

Release workflow inputs consumed by the AppHost:

| Configuration key | Source | Purpose |
| --- | --- | --- |
| `VT_ASPIRE_CONTAINER_IMAGE_TAG` | `calculate` `package_version` | Application container tag |
| `VT_ASPIRE_CONTAINER_REGISTRY` | optional workflow variable | Target registry for image publish |
| `VT_ASPIRE_DEPLOYMENT_VERSION` | `calculate` `informational_version` | Deployment metadata environment value |
| `VT_ASPIRE_SOURCE_REVISION` | workflow commit SHA | Deployment traceability metadata |

The Aspire 17.0.1 source documents these APIs.

- [`ExecutableResourceBuilderExtensions.PublishAsDockerFile`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ExecutableResourceBuilderExtensions.cs)
- [`ContainerResourceBuilderExtensions.WithImageTag`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ContainerResourceBuilderExtensions.cs)
- [`ContainerResourceBuilderExtensions.WithImageRegistry`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ContainerResourceBuilderExtensions.cs)
- [`ResourceBuilderExtensions.WithImagePushOptions`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ResourceBuilderExtensions.cs)
- [`ResourceBuilderExtensions.WithManifestPublishingCallback`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ResourceBuilderExtensions.cs)
- [`ContainerImageAnnotation`](https://github.com/microsoft/aspire/blob/v17.0.1/src/Aspire.Hosting/ApplicationModel/ContainerImageAnnotation.cs)

## Code Organization

- `AppHost.cs`: bootstrap and hosted-profile selection
- `AppHostComposition.cs`: primary orchestration map, kept short and dependency ordered
- `AppHostResourceExtensions.cs`: infrastructure and service resource wiring, including core tag and digest pins
- `DevelopmentProjectResourceExtensions.cs`: development endpoint and environment defaults
- `PerformanceTestingResourceExtensions.cs`: opt-in performance-testing executable resource wiring
- `WebAnalyticsResourceExtensions.cs`: opt-in Umami web analytics for Public Web through
  `PandaBear.SharedKernel.Aspire.Hosting.Umami`
- `ObservabilityStackResourceExtensions.cs`: opt-in gate and AppHost-specific Grafana LGTM stack naming
- `SharedKernel.Aspire.Hosting.Grafana`: reusable Aspire hosting wiring for the Grafana LGTM stack

Optional resources should stay in focused extension files when their setup would otherwise clutter the
main orchestration map.

## Features

- Aspire service discovery
- `/health` monitoring for HTTP project resources
- dependency orchestration with `WaitFor()` and `WaitForCompletion()`
- local admin tools through `.WithPgWeb()` and `.WithRedisInsight()`
- opt-in performance smoke execution through `admin-performance-smoke`
- opt-in local Grafana LGTM stack through `ASPIRE_ENABLE_OBSERVABILITY_STACK=1`
- opt-in read-only PostgreSQL index-health collection through
  `Aspire:Features:DatabaseObservability=true`
- opt-in self-hosted Umami web analytics for Public Web through `Aspire:Features:WebAnalytics=true`

## Running

```powershell
# Preferred when using the repo-pinned local .NET tool manifest
dotnet tool run aspire run

# Alternative using only the .NET SDK
dotnet run --project src/ViajantesTurismo.AppHost

# If you installed Aspire CLI globally or via the install script
aspire run
```

This repository pins `aspire.cli` in `.config/dotnet-tools.json`, so `dotnet tool run aspire run` is
the reproducible command for contributors and CI. A global/script installation exposes `aspire`
directly on `PATH`.

The two sign-in passwords for the local conformance users are fixed development values; every other local credential is
generated. See [Fixed local development credentials](#fixed-local-development-credentials).

The Aspire dashboard URL is printed when the AppHost starts. Use it to inspect services, logs,
traces, metrics, endpoints, and health status.

Use `Maintenance__Enabled=true` for a local maintenance rehearsal. The
[planned maintenance runbook](../../docs/operations/production-readiness.md#planned-maintenance)
describes the responses, probes, and how to reopen the services.

## Local data

Application data is ephemeral by default, following Aspire's default container lifetime: PostgreSQL,
SeaweedFS and Redis start empty on every AppHost run and are removed when it stops. Only the ClamAV
definitions cache keeps its named volume `clamav-definitions` (see below), because it is not application
data and downloading it again is slow.

To keep data between runs, opt in through configuration, for example in the AppHost user secrets:

```bash
dotnet user-secrets set "AppHost:PersistentData" "true" --project src/ViajantesTurismo.AppHost
```

With the opt-in, PostgreSQL and SeaweedFS get a persistent container lifetime and a data volume with
Aspire's default name (it ends in `-database-server-data` and `-seaweedfs-data`), and Redis gets a
persistent lifetime without a volume. A persisted PostgreSQL volume keeps the password it was created
with, so the opt-in also adds the secret parameter `database-server-password`: Aspire generates it once
and saves it in the AppHost user secrets as `Parameters:database-server-password`. Do not change or
remove that secret while the volume exists. To start over, stop the AppHost, remove the containers and
the two volumes (`podman volume ls`, then `podman volume rm <name>` for each verified name), and remove
the secret if you want a new password.

## Public Web replicas

Public Web supports an opt-in positive replica count through `Aspire:Replicas:PublicWeb`.
The default is one process. For two local instances, use:

```bash
Aspire__Replicas__PublicWeb=2 dotnet tool run aspire run
```

Aspire's existing endpoint proxy balances TCP connections, not single requests, between these processes. Public Web currently
serves read-only static server-rendered pages without interactive circuits or background jobs,
making it the first service suitable for this local scale-out check. Its health check and waits for
Catalog and Branding remain in place. Invalid counts fail during AppHost model composition.
The replicas spend one visitor admission allowance from the Redis `cache` resource, which Catalog
also uses for its public-read allowance; see
[shared visitor quotas](../../docs/operations/public-visitor-deployment-validation.md#shared-visitor-quotas).
See the [Aspire replica API](https://aspire.dev).

Multiple processes on one machine provide process redundancy and a way to test scale-out. They do
not provide host or availability-zone failover: the local proxy, backend services, and databases
remain shared points of failure. Production HA requires a deployment target that places replicas
across independent hosts, health-aware ingress, and resilient shared dependencies. Deployment replica
settings must be configured and verified for that target; this local setting alone does not establish
production HA.

Other services retain one instance until their coordination requirements have been addressed:

| Service | Readiness work before replication |
| --- | --- |
| Management Web | Blazor circuit routing and reconnect behavior; shared authentication/data-protection state |
| Catalog and Branding APIs | Cross-instance cache invalidation; shared enforcement of the Branding and mutation rate limits (public reads are shared) |
| Admin API | Coordination of background retention jobs and shared enforcement of rate limits |
| Integration Event Worker | Verify concurrent claiming, duplicate delivery handling, and cleanup ownership |
| Databases and object storage | Provider-supported replication, backup, and failover rather than duplicate local containers |

## Local malware scanning

ClamAV exposes only its private TCP `clamd` endpoint on port `3310`; it has no public endpoint or
HTTP health check. Admin.Api, Catalog.Api, and Integration Event Worker receive the
private host and port through AppHost configuration and wait for the ClamAV PING/PONG health check.

The AppHost keeps the definitions in the named volume `clamav-definitions` at `/var/lib/clamav`, and
hosted test runs mount no volume. FreshClam is enabled by default. A missing or reset
definitions volume can make the next startup take longer while definitions download and ClamAV loads
them. The AppHost does not configure a ClamAV memory limit; ensure the local container runtime has
enough memory for the daemon and its definitions. Health waits, not fixed delays, decide readiness.

To reset definitions deliberately, stop the AppHost, inspect the exact local volume with
`docker volume ls`, and then remove only that verified volume with
`docker volume rm <verified-volume-name>`. This is destructive: it deletes cached signatures and
forces a new definitions download. Do not use broad cleanup such as `docker volume prune`.

## Local OIDC conformance

Keycloak receives a dynamically allocated `localhost` HTTP endpoint for development and CI
conformance only. It is intentionally browser-facing because it hosts the authorization endpoint
used by Management Web. The AppHost declares it only in `IsRunMode`; production identity providers
remain deployment configuration and are never included in the publish model. Management Web's
enforced audience-token exchange requires a Keycloak-compatible RFC 8693 endpoint in every
deployment.

AppHost stores the following required values as local secrets. The two conformance user passwords have fixed
development values (see [Fixed local development credentials](#fixed-local-development-credentials));
the rest are generated:

- `management-web-client-secret`: Keycloak receives it as `MANAGEMENT_WEB_CLIENT_SECRET` and
  Management Web receives it as `Authentication__ClientSecret`.
- `identity-provider-conformance-user-password`: Keycloak receives it as
  `LOCAL_CONFORMANCE_PASSWORD` for the `conformance` user.
- `identity-provider-operator-conformance-user-password`: Keycloak receives it as
  `LOCAL_OPERATOR_CONFORMANCE_PASSWORD` for the `operator-conformance` user.
- `identity-provider-k6-client-secret`: Keycloak receives it as `LOCAL_K6_CLIENT_SECRET` for the k6 service account.
- `identity-provider-admin-password`: Keycloak receives it as `KC_BOOTSTRAP_ADMIN_PASSWORD` for
  the `admin` bootstrap user.

The imported confidential client ID is `web-app`. Keycloak permits only the local dynamic
`https://localhost:<port>` and `https://127.0.0.1:<port>` host origins; Keycloak does not support
an exact callback path with a dynamic HTTPS port. The configuration is local-conformance only and
has no browser web origins because Management Web is a server-side BFF. Only the fixed development
passwords listed in the credentials section belong in source control; real credentials never do.

`web-app` requests the approved Admin, Catalog, and Branding API scopes during sign-in. The protected
server-side BFF ticket retains the source token, then obtains or reuses a protected cached exchanged
token for the exact backend audience. Each backend receives only its exchanged token; neither token
reaches the browser.
`conformance-test-client` permits password grants solely for owned integration and browser-test
setup; it is a local realm client and is not a production client.

SeaweedFS keeps its objects only for the run unless `AppHost:PersistentData` is set (see Local data). Its access
and secret keys are
persisted Aspire parameters. To override them locally, use the
AppHost user-secrets store and omit resolved values from source control:

```bash
dotnet user-secrets set "Parameters:seaweedfs-access-key" "<local-access-key>" --project src/ViajantesTurismo.AppHost
dotnet user-secrets set "Parameters:seaweedfs-secret-key" "<local-secret-key>" --project src/ViajantesTurismo.AppHost
```

Use deployment-managed secret stores for production. Do not copy generated credentials, connection
strings, endpoint URLs, scanner responses, or uploaded content into documentation or settings files.

## Fixed local development credentials

Only the credentials you type to sign in to our own applications are fixed. Everything that tools or
services exchange among themselves stays generated and wired automatically by the AppHost: the
Management Web and k6 client secrets, the PostgreSQL password (Aspire configures PgWeb's connection
itself), and the SeaweedFS keys. The Keycloak admin password is also generated; it is only needed for
the Keycloak admin console, which is not one of our apps.

The fixed values are intentionally public, work only against local containers, and live under
`Parameters:` in `src/ViajantesTurismo.AppHost/appsettings.Development.json`. Only the Development
environment loads that file; the `Properties/launchSettings.json` profiles select it. The AppHost keeps
declaring both parameters with `AddGeneratedSecret`, so a run without a configured value still gets a
random one.

| Sign-in | Parameter | User | Password |
| --- | --- | --- | --- |
| Conformance user (`LOCAL_CONFORMANCE_PASSWORD`) | `identity-provider-conformance-user-password` | `conformance` | `conformance123` |
| Operator conformance user (`LOCAL_OPERATOR_CONFORMANCE_PASSWORD`) | `identity-provider-operator-conformance-user-password` | `operator-conformance` | `operator123` |

Keycloak listens on a dynamic `localhost` port; read the endpoint from the Aspire dashboard. The
imported realm is `viajantes`.

Rules:

- Never reuse these values in a shared, hosted, or production environment. Both parameters are
  declared in run mode only, so `aspire publish` omits them, and published services receive their
  credentials from their deployment environment.
- Precedence, highest first: `Parameters__<name>` environment variables, user secrets, then
  `appsettings.Development.json`. To use a different local value, run
  `dotnet user-secrets set "Parameters:<name>" "<value>" --project src/ViajantesTurismo.AppHost`.
- Keycloak imports the realm users only when it creates its data. A Keycloak instance first started
  with generated user passwords keeps them until you reset its data.
- To add another credential that a person types into one of our apps, declare it with
  `AddGeneratedSecret` inside the run-mode gate, add its fixed value to `appsettings.Development.json`,
  and add a row above. `LocalDevelopmentCredentialsTests` fails when the settings file, the parameter names, and this
  table drift apart. Do not fix
  machine-to-machine secrets or credentials of third-party tools.

## Performance Smoke Resource

The AppHost can run the Admin k6 smoke scenario after the Admin API starts:

```bash
VT_ASPIRE_ENABLE_PERFORMANCE_TESTS=1 dotnet tool run aspire run
```

The resource is intentionally disabled by default so regular AppHost runs do not execute load tooling.
It is a `grafana/k6` container from `PandaBear.SharedKernel.Aspire.Hosting.K6` that waits for the Admin API and the identity
provider and starts only when you start it from the dashboard or with `aspire resource`. It signs in with the
`k6-smoke` service account (the `Reader` role) and a generated secret parameter. For profiles, thresholds, security
defaults, and result output, see `tests/performance/README.md` and `tests/performance/k6/README.md`.

## Trusted Telemetry Gateway and Observability Stack

Every supported AppHost profile starts the pinned OpenTelemetry Collector and uses the repository-owned
forwarding contract to route compatible Aspire-annotated application telemetry through it before
the Aspire dashboard, unless `AppHost:External:Otlp:Endpoint` is set. Then no gateway starts, every project exports OTLP over
gRPC straight to that external collector, and the external collector must do the privacy sanitizing. Add the local Grafana LGTM backends with:

```bash
ASPIRE_ENABLE_OBSERVABILITY_STACK=1 dotnet tool run aspire run
```

The resources are:

- always-on `opentelemetry-collector`: drops all span events, clears trace status descriptions,
  removes explicit sensitive/high-cardinality trace attributes, and routes sanitized signals
- optional `grafana`: local dashboard UI with provisioned datasources and dashboards
- optional `loki`: log backend
- optional `tempo`: sanitized trace backend
- optional `prometheus`: metric backend scraping the Collector's Prometheus exporter and its internal metrics on port 8888

With the local stack enabled, `Aspire:Features:PostgreSqlServerMetrics=true` adds
server connection metrics for the AppHost-owned PostgreSQL instance. Configure the
dedicated monitoring credentials and permissions described in
[PostgreSQL observability](../../docs/architecture/postgresql-observability.md#postgresql-server-connection-metrics).

Raw telemetry exists on the trusted application-to-Collector hop. AppHost forwarding covers the
normal AppHost OTLP annotation contract, but a manually constructed exporter or a process outside this
AppHost can send directly to another endpoint and bypass the gateway. Restrict backend network access
accordingly. The Aspire dashboard remains available for local inspection. Grafana is added for
source-controlled datasource, provisioning, and dashboard validation work. Configuration lives under
`observability/` at the repository root; reusable gateway/stack wiring lives in
`SharedKernel.Aspire.Hosting.Grafana`.

The checked-in gateway and backend configuration is local-only: its YAML does not require Collector
receiver TLS or client authentication, although Aspire may inject development-certificate TLS under an
HTTPS launch profile. Tempo transport is insecure, Loki uses HTTP, and Grafana permits anonymous local
Administrator access. Deployments must provide authenticated and encrypted Collector ingress and
downstream transport, restrict direct backend endpoints, use non-anonymous backend access, and keep
credentials out of source-controlled configuration.

## Database Observability Resource

`database-observability` starts after database migrations and applies the reusable
`SharedKernel.Observability.Npgsql` monitor to both `admin-database` and `catalog-database`. It does
not receive application database references and never falls back to application credentials.

The resource is absent unless the AppHost uses the `Full` profile and
`Aspire:Features:DatabaseObservability=true` is configured. When it is enabled, configure these
AppHost parameters through user secrets or deployment configuration:

```text
Parameters:admin-index-health-connection-string=<least-privilege admin monitoring connection>
Parameters:catalog-index-health-connection-string=<least-privilege catalog monitoring connection>
```

Use a monitoring role with only the statistics access documented in
[`docs/architecture/postgresql-observability.md`](../../docs/architecture/postgresql-observability.md).
Do not put those connection strings in source-controlled configuration.

## Coverage

The AppHost project is local orchestration code and is excluded from Coverlet MTP coverage
collection by `tests/testconfig.json`.

Coverage of services launched as separate AppHost child processes is not automatic. Passing an
Aspire-backed test does not prove that its child-service code was instrumented. Missing coverage
evidence for changed source fails the repository gate; resolve instrumentation or add appropriate
direct tests rather than broadening exclusions. See
[quality gates](../../docs/ci/quality-gates.md#coverage-collection) for the collection boundary and
changed-code policy.

## Dependencies

- **.NET Aspire**: orchestration framework
- **ViajantesTurismo.Resources**: resource name constants
