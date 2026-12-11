# ADR-018: Test Parallelization with xUnit v3 Assembly Fixtures

**Status**: Accepted — 2026-02-28; amended 2026-07-19, 2026-10-24, 2026-10-25, 2026-11-29, December 2026

## Context

Integration and browser tests once ran one after another, because collection definitions serialized them although
most tests were safe to run in parallel. Every hosted test needs real infrastructure: PostgreSQL, Redis, Keycloak,
ClamAV, SeaweedFS, the OpenTelemetry Collector, and one or more full AppHost runs. Each AppHost run starts its own DCP
and application processes, so the number of stacks, not the number of tests, sets the memory and connection budget.

Sharing an expensive fixture across an assembly with xUnit v3 assembly fixtures, and giving each test its own data, is
the recommended xUnit and Aspire pattern; the
[assembly fixture guidance](../../tests/ASSEMBLY_FIXTURE_GUIDANCE.md) records it. This ADR records the choices made on
top of that pattern.

## Decision

- **One hosted test assembly.** The six container-dependent test projects compile into
  `ViajantesTurismo.HostedTests`. One assembly fixture owns one container per infrastructure service. The former
  project names survive as namespaces, and architecture checks replace the project-level compiler boundary between
  HTTP, persistence and browser seams. CI runs the assembly once, in the `hosted-tests` slice.
- **Containers start on demand.** The fixture starts each container the first time a selected test needs it, behind a
  gate that starts it once, so a filtered run pays only for the services it uses.
- **At most three shared application stacks.** `api` and `system` serve every test that owns its data and live until
  the assembly ends. `system-isolated` serves only the tests that need app-wide state of their own, in one collection
  whose fixture stops the stack when it finishes.
- **A throwaway, non-durable test PostgreSQL server.** The fixture's own server turns off `fsync`,
  `synchronous_commit` and `full_page_writes` and raises `max_connections` to 500. The AppHost keeps its durable
  defaults and 200 connections.
- **No thread cap.** The hosted assembly runs one test per logical processor with the conservative algorithm; every
  Npgsql pool is bounded and closes idle connections after 15 seconds.

## Consequences

- A test must own its data and must not assert exact global counts; a test that needs app-wide state joins the
  isolated collection.
- Project boundaries no longer stop one hosted seam from calling another; architecture checks carry that rule.
- The non-durable server loses its data on a crash. That is acceptable only because every test database is created
  for the run and thrown away. Before this change, `DROP DATABASE` checkpoints took 70–80% of the server's active
  connection time; afterwards they took 18–27%.
- Timing-sensitive tests need budgets that hold at full parallelism; the booking concurrency scenario waits up to
  30 seconds.
- Measurements, stack membership and pool sizing are maintained in the
  [HostedTests README](../../tests/ViajantesTurismo.HostedTests/README.md#shared-application-stacks).

## Alternatives Considered

1. **A collection or class fixture per test group.** Rejected: each group would start its own Aspire stack and
   databases, which is the cost the shared fixture removes.
2. **One application stack per isolation need.** Tried and replaced: eight stacks held until the end of the run peaked
   near 16 GB and exhausted PostgreSQL's 200 connections.
3. **A fixed thread cap (4, then 12).** Replaced: on a 24-core host the cap cost wall time while memory followed the
   number of stacks, not threads.
4. **A lease gate that limits concurrent test database leases.** Rejected: a budget built from pool maxima admits
   about seven tests, fewer than ran safely; tests that hold one lease while taking another can deadlock below
   T × (k − 1) + 1 permits; and the SharedKernel lease has no release hook to wrap.
5. **No parallelization.** Rejected: it wastes CI and local time.

## Links

- [Architecture Decisions Index](../ARCHITECTURE_DECISIONS.md)
- [HostedTests README](../../tests/ViajantesTurismo.HostedTests/README.md)
- [Assembly fixture guidance](../../tests/ASSEMBLY_FIXTURE_GUIDANCE.md)
- [xUnit v3 shared context](https://xunit.net/docs/shared-context)
- [Aspire: manage the AppHost in tests](https://aspire.dev/testing/manage-app-host/)
- [PostgreSQL: non-durable settings](https://www.postgresql.org/docs/current/non-durability.html)
