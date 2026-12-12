# ADR-035: PostgreSQL Access Policy

## Status

Accepted.

## Context

Catalog uses PostgreSQL for relational read models, public content, integration outbox records,
event streams, and projection checkpoints. EF Core fits tables owned by a `DbContext`, migrations,
LINQ query composition, and change tracking. Raw Npgsql fits append-only event streams,
checkpoints, hot SQL paths, batching, and provider-specific operations that should not pretend to
be relational aggregates. Using one data access technology everywhere would fit one of these
workloads badly.

## Decision

Split PostgreSQL access by workload:

- Use EF Core for schema-owned relational state, migrations, outbox records, and read models where
  query composition or change tracking is useful.
- Use raw Npgsql for event stores, projection checkpoints, hot-path SQL, and provider-specific
  append or claim operations.
- The Catalog EF Core migration creates the event-sourcing schema, so the migration service applies
  it with the other migrations and no hosted initialization service is added for it.
- When both an EF Core and a raw Npgsql adapter implement the same Application port, keep them
  swappable through explicit DI composition and add contract tests that prove behavioral parity.

The shared data source, short-lived `DbContext`, and no-generic-repository defaults are in the
[coding guidelines](../CODING_GUIDELINES.md#postgresql-data-access).

## Consequences

- Event-sourcing and checkpoint operations can use provider-specific SQL without leaking Npgsql into
  Application or Domain projects.
- Two data access styles must be understood and maintained, and `DbContext` lifetime and transaction
  behavior stay EF Core-specific.
- A raw Npgsql replacement for an EF Core store needs a real port, explicit composition, and parity
  tests before it becomes interchangeable.

## Alternatives

- **EF Core for everything.** Not chosen: append-only streams, checkpoints, and claim queries would fight change
  tracking and generated SQL.
- **Raw Npgsql for everything.** Not chosen: it gives up migrations, LINQ composition, and change tracking for ordinary
  relational state.

## Links

- [Architecture Decisions index](../ARCHITECTURE_DECISIONS.md)

## References

- <https://www.npgsql.org/doc/basic-usage.html>
- <https://www.npgsql.org/efcore/>
- <https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/>
- <https://learn.microsoft.com/en-us/ef/core/managing-schemas/migrations/>
