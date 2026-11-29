# ADR-018: Test Parallelization with xUnit v3 Assembly Fixtures

**Status**: Accepted — 2026-02-28; amended 2026-07-19, 2026-10-24, 2026-10-25

## Context

Previously, all system and integration tests ran sequentially due to the browser-test collection and
`[Collection("Admin API")]` collection definitions. This caused the test suite to be slow and inefficient, even though
most individual tests were parallel-safe.

xUnit v3 introduced **Assembly Fixtures**, which provide a single fixture instance shared across the entire test
assembly without impacting parallelization. This allows us to unify infrastructure (Aspire app, PostgreSQL, Redis) while
enabling tests to run concurrently.

## Decision

We implement test parallelization using:

1. **Assembly Fixtures**: Use a shared Aspire-hosted `ApiFixture` for the parallel-safe Admin integration lane and
   a shared Aspire-hosted `AspireSystemTestFixture` for the parallel-safe browser lane. Each attribute lives in its
   own test assembly:

    Integration test assembly:

    ```csharp
    [assembly: Xunit.AssemblyFixture(typeof(ApiFixture))]
    ```

    System test assembly:

    ```csharp
    [assembly: AssemblyFixture(typeof(AspireSystemTestFixture))]
    ```

2. **Hybrid Parallel/Serial Shape**:
   - **Parallel Tests**: ordinary integration and browser system classes run concurrently by default.
   - **Serial Tests**: no Admin hosted tests currently require a serial lane. Tests use owned data and normal
      collection parallelism instead of retaining unused clean-slate base classes.

3. **Fixture-Owned Baseline Control**: Seeded defaults can support parallel-safe reads. Mutating tests create and
   assert against owned data rather than destructively resetting shared state.

4. **Parallel-Safe Patterns**:
   - Read-only tests use shared seeded data without mutation.
   - Data-mutator tests create unique data via HTTP API helpers rather than modifying seeded records.
   - List tests target owned scoped rows; other scenarios navigate directly by known identifiers.

5. **API Helpers**: A new `ApiTestHelper` class provides methods to create data (tours, customers, bookings) via the
   Admin API, enabling tests to be independent and concurrent.

## Consequences

### Pros

- **Speed**: Default concurrency avoids serial bottlenecks while endpoint isolation prevents AppHost port collisions.
- **Clarity**: Tests declare intent through owned data and deterministic routes rather than global serialization.
- **Maintainability**: No per-test fixture lifecycle overhead; shared infrastructure is initialized once.
- **Scalability**: New tests naturally run in parallel unless they need serial execution.
- **Single Source of Truth**: Aspire-managed fixtures define the canonical hosted test model.

### Cons

- **Discipline Required**: Developers must ensure parallel tests don't assert exact data counts or mutate seeded
records. Code review and the ADR documentation enforce this.
- **Serial Tests Slower**: Serial tests run sequentially after all parallel tests finish, but they are intentionally
  kept in the minority and must document why reset isolation is still required.
- **Debugging Concurrency Issues**: Race conditions in parallel tests are harder to diagnose than in sequential tests
  (though well-designed tests should not have them).

## Alternatives Considered

1. **Two Collection Fixtures** — Each collection would get its own hosted fixture instance, creating extra Aspire apps
   and databases. Rejected: defeats the purpose of parallelization and increases infrastructure overhead.

2. **IClassFixture per Test** — Each test class gets its own fixture. Rejected: same overhead as above, and no parallel
   benefit.

3. **No Parallelization** — Keep sequential execution. Rejected: wastes CI/CD time and development velocity.

## Links

- [xUnit v3 Assembly Fixtures Documentation](https://xunit.net/docs/shared-context#assembly-fixtures)
- [Architecture Decisions Index](../ARCHITECTURE_DECISIONS.md)

## Hosted-test consolidation — 2026-10-24

The six container-dependent projects now compile into `ViajantesTurismo.HostedTests`. One native
xUnit assembly fixture owns PostgreSQL, Redis, Keycloak, ClamAV, SeaweedFS and the collector.
Typed class fixtures receive that owner through native constructor injection. Parallel collections
remain enabled. Distinct application stacks retain separate databases, realms and owned test data.
The previous project names survive as test namespaces for filtering; the project-level compiler
boundary is replaced by architecture checks. CI executes this assembly once in its hosted-test job.
Garage evaluation coverage was intentionally removed. Reusable PostgreSQL lease ownership belongs
to `PandaBear.SharedKernel.Npgsql.Testing`; no custom runner or cross-process coordinator is added.

## Demand-driven infrastructure — 2026-10-25

The assembly fixture no longer starts its containers in `InitializeAsync`: xUnit creates it whenever one test is selected, so
a filtered run paid for all six. It now composes one explicit-start infrastructure application on first demand and starts each
container once, through its own gate, when a test first needs it. Ownership and disposal order are unchanged, and a failed
start fails only the tests that need that container. See the
[HostedTests README](../../tests/ViajantesTurismo.HostedTests/README.md#demand-driven-infrastructure).

## Shared application stacks — 2026-11-29

The fixture had grown to eight application stacks, one per isolation need, and kept each of them until the assembly
ended. Every stack is a full AppHost run with its own DCP, so a local run on a 24-core host peaked near 16 GB with 68
`dcp` and 30 application processes. Its 24 parallel classes also exhausted PostgreSQL's 200 connections. The run now
starts at most three stacks and reuses them:

- `api` (Admin profile) and `system` (System profile) are shared by every test that owns its data and live until the
  assembly ends.
- `system-isolated` serves only the tests that need app-wide state of their own. These are the document scenarios'
  per-address mutation rate-limit budget and the Management dashboard counts of Catalog evidence. Those tests form one
  xUnit collection, whose collection fixture stops the stack and drops its databases when the collection finishes.
- The concurrent AppHost check uses the shared `api` stack and the isolated stack instead of two stacks of its own.
  The Catalog inbox HTTP inspection runs on the shared `api` stack, whose Admin profile has no Catalog event consumer.

An assembly-specific runner configuration caps the hosted assembly at four classes with the conservative algorithm.
That matches what a 4-core CI runner runs, whatever the host's core count. Every Npgsql pool is bounded and closes
idle connections after 15 seconds, so the worst case stays below `max_connections` without raising it. See the
[HostedTests README](../../tests/ViajantesTurismo.HostedTests/README.md#shared-application-stacks).

Aspire recommends creating the AppHost once and sharing it across tests, because it is costly to create. Its testing
builder randomizes ports, so several AppHosts can still run at once when a test needs that.
xUnit documents assembly and collection fixture lifetimes and the conservative and aggressive parallel algorithms.
Npgsql keeps one pool per data source, and that pool holds up to 100 connections and idles for 300 seconds by default.

- [Aspire: manage the AppHost in tests](https://aspire.dev/testing/manage-app-host/)
- [Aspire: testing overview](https://aspire.dev/testing/overview/)
- [xUnit shared context](https://xunit.net/docs/shared-context)
- [xUnit runner configuration](https://xunit.net/docs/config-xunit-runner-json)
- [xUnit parallel algorithms](https://xunit.net/docs/running-tests-in-parallel)
- [Npgsql connection string parameters](https://www.npgsql.org/doc/connection-string-parameters.html)
- [Npgsql data sources and pooling](https://www.npgsql.org/doc/basic-usage.html)
