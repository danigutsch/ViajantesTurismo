# Hosted integration and system tests

This project combines real infrastructure, HTTP and browser tests in one native xUnit v3 assembly.
Run it with `dotnet test --project tests/ViajantesTurismo.HostedTests` or run the complete solution.

The assembly fixture owns six infrastructure containers: PostgreSQL, Redis, Keycloak, ClamAV,
SeaweedFS and the OpenTelemetry Collector. It starts none of them up front: a container starts the
first time a selected test needs it (see [Demand-driven infrastructure](#demand-driven-infrastructure)).
Garage evaluation tests have been removed.
At most three application stacks share those services (see [Shared application stacks](#shared-application-stacks)).
Each stack starts on demand with its own databases, Keycloak realm and media bucket, and each test scenario owns its
data. The assembly stops application instances before disposing database leases and infrastructure. No custom runner
is required.

Namespaces follow the folder layout under `ViajantesTurismo.HostedTests`; class names and traits are unchanged. Use `--filter-namespace`,
`--filter-class` or `--filter-trait` to select a seam. Playwright browser installation is required only when browser
tests run. The tests use Chromium; the Firefox and WebKit policy checks run only when `VT_BROWSER_ENGINES` selects them, as
described in the [security baseline](../../docs/security/security-baseline.md#browser-security-headers).

| Folder | Entry point and responsibility |
| --- | --- |
| Admin/Infrastructure | Direct persistence, migrations, PostgreSQL locking and constraints |
| Admin/Api | HTTP contracts and API persistence interactions |
| Admin/System | Browser workflows, semantic UI assertions and cross-deployable HTTP checks |
| Catalog/Infrastructure | Persistence and storage adapters |
| Catalog/Media | Real malware scanning and SeaweedFS protocol behavior |
| Management/Security | Real security persistence, protected tickets and token storage |

Compiler isolation between these test groups is replaced by explicit namespaces and architecture
checks. Keep test bodies at their intended entry points; database setup and fault injection remain
in typed scenario helpers. Retain repository parallelism and create owned data instead of global resets.
The Admin browser guard checks calls to private fixture operations. The
[exception list](../../.config/hosted-browser-state-exceptions.json) records the reviewed audit actor
lookup for BFF conformance. Duplicate event delivery uses the nonbrowser System fixture with typed
clients and test-owned transport replay.
The persistence guard checks `Catalog/Media` test bodies at the scanner and object-storage seams.
Catalog tests that require PostgreSQL belong in `Catalog/Infrastructure` with a test-owned database lease.
SharedKernel owns PostgreSQL database leasing and bounded cleanup; application-specific fixtures,
configuration, authentication and business assertions stay in this project.

Use `--filter-trait Scope=system` to run the cross-deployable workflows. Unit tests of the
hosted test helpers live next to those helpers and use `Scope=unit`. The System cases share
the `system` application stack owned by the assembly fixture.

Local and CI runs use the same assembly-owned lifecycle. Every application stack leases fresh
Admin, Catalog, and security databases and receives its own Keycloak realm and media bucket.
The scanner, telemetry collector, and cache are owned by the test run. The concurrent AppHost
test creates a customer through the shared Admin API and verifies that the isolated stack's API cannot read it.

## Shared application stacks

Each application stack is a full AppHost run with its own DCP, so the run starts as few as it can and reuses them.
A test that only needs its own data uses a shared stack. Only a test that needs app-wide state of its own uses the
isolated stack, and then it joins the `IsolatedSystemStackGroup` collection.

| Stack | Profile | Lifetime | Consumers |
| --- | --- | --- | --- |
| `api` | Admin | First demand to assembly end | `ApiFixture` classes and the Catalog inbox HTTP inspection |
| `system` | System | First demand to assembly end | `AspireSystemTestFixture`, its browser and HTTP workflows, and the Public Web replica quota check |
| `system-isolated` | System | First demand to the end of its collection | Document endpoints, Management dashboard counts, concurrent AppHosts |

Each stack keeps its Redis keys, such as visitor quotas, in a logical database of its own on the run's Redis container; tests
that exercise Redis directly use the next free database through `GetTestCacheConnectionString`. The Public Web replica quota
check starts a second Public Web replica in the test process next to the stack's own process. The stacks do not use Aspire
replicas: the pinned SharedKernel test application cannot stop following a replicated resource's logs, so such a stack never
finishes stopping.

The isolated stack exists for app-wide state that a test cannot scope to its own rows:

- The Admin API limits mutations per remote address, and every hosted test calls it from loopback. The document
  scenarios would otherwise spend the shared Admin stack's budget, so they run on the isolated stack.
- The Management Operations cards count all Catalog inbox duplicates and pending Gallery wakes. The shared System stack
  replays deliveries in other tests, so those two browser checks count only their own evidence on the isolated stack.

The Catalog inbox HTTP inspection asserts an empty inbox on the shared `api` stack. The Admin profile runs no Catalog
event consumer, so the inspection's own deliveries are the only Catalog inbox entries there. Keep it that way, or move
the inspection to the isolated collection.

The tests of the isolated collection run one after another, in parallel with the other collections.
`IsolatedSystemStackFixture` stops the stack and drops its databases when the collection finishes. At most three
stacks run at once.

Stacks build one at a time. Before an AppHost run launches its project resources, Aspire builds them with a
[coordinated .NET build](https://aspire.dev/integrations/frameworks/dotnet/dotnet-host/#coordinated-builds-and-restore)
into the projects' shared `bin` and `obj` folders. Aspire orders the builds within one AppHost, not across two. When two
stacks built together on stale outputs, both wrote the same `deps.json` and failed with `MSB4018`. Each stack start
therefore holds SharedKernel's `CoordinatedBuildGate.Shared` until its build resources end, and the rest of the starts
run concurrently. The wait for the gate counts against the stack's start budget. The infrastructure application runs only
containers, so it builds nothing and takes no gate.

### Parallelism and PostgreSQL connections

`ViajantesTurismo.HostedTests.xunit.runner.json` replaces the shared runner configuration for this assembly. It keeps
the conservative algorithm and sets no thread cap, so xUnit runs one test per logical processor. A command-line
`--max-threads` still overrides it. An earlier cap of 12 was removed in December 2026: on a 24-core host, fifteen full
runs at 24 took 230 to 312 seconds and the run peaked at 6 GB. Memory follows the three stacks more than the thread
count, and the tests mostly wait on HTTP and PostgreSQL. A test that waits for a timing condition needs a budget that
holds at this parallelism; the booking concurrency scenario waits up to 30 seconds for that reason.

`HostedTestFixture` bounds every Npgsql pool with SharedKernel's `PostgreSqlConnectionPoolOptions`. A test-owned
database's pools hold at most five connections, and each application pool of a stack holds at most three. Idle
connections close after 15 seconds. Each connection names its owner in `pg_stat_activity.application_name`:
`vt-hosted-tests` or `vt-stack-<stack>`. The three stacks hold about 39 application pools, 117 connections at most.
If each running test saturated two test pools, 12 tests would add 120.

The fixture starts its own server through the AppHost's `AddDatabaseServer` and appends arguments that apply to it
alone. They replace `max_connections=200` with 500, so the worst case above fits even at 24 threads, and SharedKernel's
`WithoutDurability()` turns off `fsync`, `synchronous_commit` and `full_page_writes`. The server starts empty and is
thrown away with the run.
Every `DROP DATABASE` forces an immediate checkpoint, so with durability on, dropping a test's databases waited for
every concurrent test's writes to reach the disk: drops took three quarters of the server's active connection time.
Runs peaked at 60 connections at 12 threads and 75 at 24.

## Isolated local Podman validation

On Linux with rootless Podman and `pasta`, use the repository's `repo` tool after staging a
[SharedKernel candidate](../../docs/sharedkernel/development.md#stage-the-candidate) that provides
`run-isolated-podman` with `--runtime-parent`. Use an existing overlay image store with the Hosted
fixtures' images. Run from a disk-backed checkout and keep transient engine state under the user
runtime directory.

```bash
checkout=$(pwd -P)
mkdir -p "${checkout}/.local/hosted-podman"
podman_scratch=$(mktemp -d "${checkout}/.local/hosted-podman/storage.XXXXXX")
podman_image_store=$(podman --remote=false info --format '{{.Store.GraphRoot}}')
TMPDIR="${podman_scratch}" UseSharedCompilation=false MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=false \
  dotnet repo run-isolated-podman \
  --image-store "${podman_image_store}" --network-helper pasta \
  --runtime-parent "${XDG_RUNTIME_DIR:?Set XDG_RUNTIME_DIR to the user runtime directory}" -- \
  dotnet test --project tests/ViajantesTurismo.HostedTests -c Release -- \
  --filter-class '*MediaInfrastructureContainerTests' \
  --filter-class '*SeaweedFsWebIdentityTests'
```

The focused run covers malware scanning, signed and unsigned S3 operations, and TLS workload
identity. The runner shares the image store read-only and verifies teardown of its private runtime.
The child inherits the environment, which turns off the compiler server and MSBuild node reuse. After the child
exits, the runner fails the run when a process it owns, such as a `VBCSCompiler` that a build started, is still running.
Aspire restores and builds the stacks' projects inside the child even when the tests themselves run with `--no-build`.
That restore is a no-op and nothing recompiles when the child sees the restore inputs of the build before it, so
build and run from the same shell. `Directory.Build.props` adds the trailing separator to `NUGET_PACKAGES`, so only
the folder itself has to match. A changed input makes the child rewrite every `project.assets.json` of the stacks'
projects and recompile them before the first stack starts.
If teardown reports a retained runtime directory, use that path to inspect the failed run.

For the full Hosted suite, use a candidate with managed child logs. Supply a caller-owned log
directory outside the disposable engine paths. The runner retains `stdout.log` and `stderr.log`
there, with a 64 MiB limit per stream. Use a new directory for each run. An existing log prevents
the command from starting the engine.

```bash
checkout=$(pwd -P)
mkdir -p "${checkout}/.local/hosted-podman"
run_directory=$(mktemp -d "${checkout}/.local/hosted-podman/run.XXXXXX")
mkdir "${run_directory}/tmp"

podman_image_store=$(podman --remote=false info --format '{{.Store.GraphRoot}}')
TMPDIR="${run_directory}/tmp" UseSharedCompilation=false MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=false \
  dotnet repo run-isolated-podman \
  --image-store "${podman_image_store}" --network-helper pasta \
  --runtime-parent "${XDG_RUNTIME_DIR:?Set XDG_RUNTIME_DIR to the user runtime directory}" \
  --timeout-seconds 1800 --log-directory "${run_directory}" --max-log-bytes 67108864 -- \
  dotnet test --project tests/ViajantesTurismo.HostedTests -c Release
```

The runner returns the test process's exit status after verified teardown. Engine diagnostics
go to the caller's standard error. Partial logs remain available if the child fails or times out.

### Verify a consumer candidate with Podman

Use the [committed Linux recipe](../../.config/consumer-verification-podman.json) with a published
candidate that supports both recipe inputs and managed child logs. Supply the existing image store
and runtime parent, plus separate directories for the full solution and focused storage results.
Keep the verifier scratch on ext4. Use the existing Hosted and browser prerequisites for the full suite, including
`VT_WCAG_ENGINE_PATH` from [Web quality](../../docs/testing/WEB_QUALITY.md). Run under `umask 022`: rootless
containers read the clone's bind-mounted configuration as another user.

```bash
checkout=$(pwd -P)
mkdir -p "${checkout}/.local/hosted-podman" "${checkout}/TestResults"
scratch=$(mktemp -d "${checkout}/.local/hosted-podman/verify.XXXXXX")
results=$(mktemp -d "${checkout}/TestResults/consumer-podman.XXXXXX")
mkdir "${results}/suite-results" "${results}/storage-results"
podman_image_store=$(podman --remote=false info --format '{{.Store.GraphRoot}}')

TMPDIR="${scratch}" timeout --signal=INT --kill-after=180s 1800s \
  dotnet release verify-consumer --candidate .local/sharedkernel-feed/candidate.json \
  --output "${results}/consumer-compatibility.json" \
  --recipe .config/consumer-verification-podman.json \
  --recipe-input "image-store=${podman_image_store}" \
  --recipe-input "runtime-parent=${XDG_RUNTIME_DIR:?Set XDG_RUNTIME_DIR to the user runtime directory}" \
  --recipe-input "solution-results=${results}/suite-results" \
  --recipe-input "storage-results=${results}/storage-results"
```

Both test steps use the same built clone and start their own engine in order. Each step runs its child
through `env` with the same compiler server and node reuse settings, and so does OpenAPI generation. The solution
child has 1,260 seconds and runs one test module at a time. The focused child has 180 seconds
and requires all six storage tests. The entire verification has a 30-minute deadline, with a
three-minute grace period for cleanup after interruption. Both engines read from the caller's
image store. Each results directory retains its reports and two 64 MiB child logs after the
clone is removed. The compatibility record is written alongside those directories.

## Demand-driven infrastructure

`HostedTestFixture.InitializeAsync` starts nothing, because xUnit creates an assembly fixture whenever one test is selected.
The first test that needs infrastructure makes the fixture compose one Aspire application with all six containers as
explicit-start resources. Each container then starts once, when a test first asks for it.

| What the selected tests need | Containers started |
| --- | --- |
| Only pure helpers, such as `PostgreSqlTestCleanupTests` | None, and no Aspire application |
| Only leased databases, such as the PostgreSQL persistence seams | PostgreSQL |
| `Catalog/Media` | ClamAV and SeaweedFS |
| An `Admin/Api` stack | PostgreSQL, Keycloak, ClamAV, SeaweedFS and the collector, but not Redis |
| An `Admin/System` stack or the whole project | All six |

- Start a container only through `HostedTestFixture`: starting one twice recreates it and loses its data. Read endpoints and
  connection strings through its asynchronous accessors (`GetPostgreSqlConnectionString`, `GetIdentityProviderEndpoint`,
  `GetClamAvEndpoint`, `GetSeaweedFsEndpoint`, `GetApplication`) and lease databases through `Databases`.
- Each container, the infrastructure application and each application stack has its own three-minute start budget. A start
  that fails or times out is remembered: the tests that need it fail with an error that names it, and the others are
  unaffected.
- The start runs on a token the fixture owns, so cancelling the test that triggered it abandons only that test's wait.
- The PostgreSQL start completes when the `fixture` database is healthy, which Aspire creates after the server.
- `ConformanceUserId(stack)` is valid only after the identity provider has been demanded.
- Aspire reserves each host port only inside the infrastructure application, so a container that starts late can find its port
  taken by another process, such as a parallel run. That start fails like any other; run the tests again.
- ClamAV runs with the definitions of its pinned image (`WithFreshClam(false)`), so a run downloads none. `clamd` answers a
  `PING` after about eight seconds either way.
- No hosted container mounts a named volume, so a run leaves none behind. Earlier runs left `clamav-hosted-<id>-definitions` and
  `seaweedfs-hosted-<id>-data`; remove only exact names you recognize with `podman volume rm <name>`.
- The gates are SharedKernel's `OnDemandResource<T>`, and `Databases` is built with
  `new PostgreSqlTestDatabasePool(ct => postgres.Get(ct))`, which contacts no server until the first database is created.

## PostgreSQL fixture ownership and cleanup

Use `HostedTestFixture.Databases.Create(ct)` for a test-owned database and dispose the lease with
`await using`. Catalog gallery placement and Management security persistence use those leases.
The Admin document stores use `PostgreSqlTestServerFixture`, which also leases through the shared
pool and borrows the same assembly-owned server. The full Admin API and browser cases use their
existing application stacks and the same assembly owner.

SharedKernel's lease releases the database even if the test token is cancelled. Startup and
cleanup preserve the identity of the owned resource. The first orphan-container report lacked
an owner identity and an Aspire trace, so the validation below measures the current lifecycle.
[SharedKernel fixture guide](https://github.com/danigutsch/PandaBear.SharedKernel/blob/main/src/SharedKernel/SharedKernel.IntegrationTesting/README.md).

- The default-parallel focused run passed 44 tests covering database cancellation and isolation,
  the Admin document store, Catalog gallery placement, and Management security persistence.
- Thirty fresh browser test hosts also completed against the shared fixture without manual cleanup.
- A controlled Linux interruption sent `SIGINT` while a test held an active PostgreSQL lease.
  The probe identified the container by its mapped port and Aspire creator and resource labels.
  The runner recorded cancellation, and that exact container was gone after 15.5 seconds.
  Forceful process termination relies on the container runtime and can leave a resource behind.

For a cleanup failure, inspect the runner's Aspire logs and the container with the matching creator
and resource labels. Compare the owner process and resource ID before acting on a container.
Run the four PostgreSQL coverage groups with the hosted test runner.

```bash
dotnet test --project tests/ViajantesTurismo.HostedTests/ViajantesTurismo.HostedTests.csproj \
  --filter-class '*PostgreSqlTestServerFixtureTests' \
  --filter-class '*DocumentStorePostgreSqlTests' \
  --filter-class '*GalleryPlacementPostgreSqlTests' \
  --filter-class '*ManagementSecurityPersistencePostgreSqlTests'
```

## Explicit Catalog archive rehearsal

`CatalogRolloutArchivePostgreSqlTests` is an explicit test, so ordinary runs leave it out. It takes a
custom-format archive of the governed Catalog baseline with one seeded published tour, applies the
whole Catalog forward order, restores the archive into a second database, and compares the restored
history, table owner, journal and runtime read with the predecessor. `pg_dump` and `pg_restore` run
inside a PostgreSQL container that the caller starts and removes. The fixture accepts only the
PostgreSQL 18.4 image the AppHost pins and a single loopback port.

```bash
export CONTAINERS_STORAGE_CONF=<absolute path to the storage.conf of the rootless image store>
export VT_TEST_CATALOG_ARCHIVE_PASSWORD=<generated password>
export VT_TEST_CATALOG_ARCHIVE_CONTAINER=$(podman --remote=false run --detach --rm \
  --env POSTGRES_PASSWORD="${VT_TEST_CATALOG_ARCHIVE_PASSWORD}" --publish 127.0.0.1::5432 \
  36e92b0342c51750d731d85ff4d759333d6827dd54f35e7039b5336b873d7168)
dotnet test --project tests/ViajantesTurismo.HostedTests/ViajantesTurismo.HostedTests.csproj -- \
  --filter-class '*CatalogRolloutArchivePostgreSqlTests' --explicit only
podman --remote=false rm --force "${VT_TEST_CATALOG_ARCHIVE_CONTAINER}"
```

## Integration and system test seams

Each entry links to an existing test exercising a registered entrypoint. Keep this table aligned with
the [test taxonomy inventory](../../.config/test-taxonomy.json) when the suite adds or moves a seam.

| Suite | SUT | Type | Dependency mode | Tested entry point |
| --- | --- | --- | --- | --- |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Admin.Api` | `Integration` | `aspire-services` | [Admin HTTP clients against separate Aspire stacks](Admin/Api/Infrastructure/ConcurrentAspireTestApplicationTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Admin.Infrastructure` | `Integration` | `postgresql` | [Document persistence in the leased PostgreSQL fixture](Admin/Infrastructure/Documents/DocumentStorePostgreSqlTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Admin.IntegrationEventWorker` | `Integration` | `postgresql` | [Branding event replay through the PostgreSQL worker scenario](Admin/Infrastructure/Branding/BrandingWorkerReproductionTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.AppHost` | `System` | `browser-and-aspire` | [Booking journey through the hosted system stack](Admin/System/Bookings/AspireHostedBookingTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Catalog.Api` | `System` | `aspire-services` | [Catalog HTTP lookup after Admin event delivery](Admin/System/PostTransportValidation/PostTransportValidationTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Catalog.Infrastructure` | `Integration` | `postgresql-and-object-storage` | [Media persistence with PostgreSQL and test-owned objects](Catalog/Infrastructure/Media/MediaUploadPostgreSqlTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Catalog.IntegrationEventWorker` | `System` | `aspire-services` | [Tour projection after duplicate delivery through the hosted event transport](Admin/System/PostTransportValidation/PostTransportReplayTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Management.Security` | `Integration` | `postgresql` | [Security stores with leased PostgreSQL databases](Management/Security/ManagementSecurityPersistencePostgreSqlTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Management.Web` | `Integration` | `browser-and-loopback-kestrel` | [Keyboard navigation through the single-host browser fixture](Management/Browser/ManagementKeyboardNavigationTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Management.Web` | `System` | `browser-and-aspire` | [Staff booking workflow on the hosted Management Web](Admin/System/Bookings/WorkflowIntegrityTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.MigrationService` | `Integration` | `postgresql` | [MigrationService forward and rollback rehearsal](Migrations/CatalogMigrationRehearsalPostgreSqlTests.cs) |
| `ViajantesTurismo.HostedTests` | `ViajantesTurismo.Public.Web` | `System` | `browser-and-aspire` | [Public Web published-tour browsing through the hosted stack](Admin/System/PostTransportValidation/PostTransportValidationTests.cs) |

### Hosted seam diagram

The flowchart zooms into this suite: the fixtures and entry points on the left, the SUTs of the table above in the
middle and the real dependencies on the right. Edge labels carry the dependency mode from the inventory. A repository
test fails when the flowchart is missing or omits a registered SUT or dependency mode.

```mermaid
flowchart LR
    suite["ViajantesTurismo.HostedTests"]
    subgraph fixtures[Fixtures and entry points]
        hosted["HostedTestFixture<br/>assembly fixture"]
        stacks["Aspire application stacks<br/>api, system, system-isolated"]
        systemFixture["AspireSystemTestFixture"]
        serverFixture["PostgreSqlTestServerFixture"]
        leases["HostedTestFixture.Databases<br/>test-owned database leases"]
        browserHost["ManagementWebBrowserTestBase<br/>ManagementWebBrowserHost on loopback Kestrel"]
    end
    subgraph integration[Integration SUTs]
        adminApi["ViajantesTurismo.Admin.Api"]
        adminInfrastructure["ViajantesTurismo.Admin.Infrastructure"]
        adminWorker["ViajantesTurismo.Admin.IntegrationEventWorker"]
        catalogInfrastructure["ViajantesTurismo.Catalog.Infrastructure"]
        managementSecurity["ViajantesTurismo.Management.Security"]
        migrationService["ViajantesTurismo.MigrationService"]
    end
    managementWeb["ViajantesTurismo.Management.Web<br/>Integration and System"]
    subgraph system[System SUTs]
        appHost["ViajantesTurismo.AppHost"]
        catalogApi["ViajantesTurismo.Catalog.Api"]
        catalogWorker["ViajantesTurismo.Catalog.IntegrationEventWorker"]
        publicWeb["ViajantesTurismo.Public.Web"]
    end
    subgraph dependencies[Real dependencies]
        postgres[("PostgreSQL")]
        redis[("Redis")]
        keycloak["Keycloak"]
        clamav["ClamAV"]
        seaweedfs[("SeaweedFS")]
        collector["OpenTelemetry Collector"]
        objects[("Test-owned objects")]
        browser["Chromium through Playwright"]
    end
    suite --> hosted
    suite --> browserHost
    hosted --> stacks
    hosted --> leases
    hosted --> serverFixture
    stacks --> systemFixture
    stacks -->|aspire-services| adminApi
    serverFixture -->|postgresql| adminInfrastructure
    serverFixture -->|postgresql| adminWorker
    serverFixture -->|postgresql| migrationService
    leases -->|postgresql| managementSecurity
    leases -->|postgresql-and-object-storage| catalogInfrastructure
    browserHost -->|browser-and-loopback-kestrel| managementWeb
    systemFixture -->|browser-and-aspire| appHost
    systemFixture -->|browser-and-aspire| managementWeb
    systemFixture -->|browser-and-aspire| publicWeb
    systemFixture -->|aspire-services| catalogApi
    systemFixture -->|aspire-services| catalogWorker
    hosted -->|starts on demand| postgres
    hosted -->|starts on demand| redis
    hosted -->|starts on demand| keycloak
    hosted -->|starts on demand| clamav
    hosted -->|starts on demand| seaweedfs
    hosted -->|starts on demand| collector
    serverFixture --> postgres
    leases --> postgres
    catalogInfrastructure --> objects
    browserHost --> browser
    systemFixture --> browser
```
