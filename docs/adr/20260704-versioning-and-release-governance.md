# ADR-032: Versioning and Release Governance

**Status**: Accepted — 2026-07-04; alpha direct evolution added 2026-07-20; trimmed to that decision 2026-12-11

## Context

The application and its HTTP API are alpha: nothing is deployed to production and no external consumer depends on an
earlier contract. Semantic Versioning and Conventional Commits are the default release signals. CI computes the
application version and release impact from commit messages with `dotnet release` (see
[Calculate Version](../ci/main-workflow.md#calculate-version)), and `PandaBear.SharedKernel.*` package versioning and
release channels belong to the SharedKernel repository.

The open question was how to change an alpha contract: keep earlier shapes alive next to the new one, or change the
current one in place.

## Decision

While an output is alpha, evolve its current code and contract directly.

- Do not keep legacy implementations, compatibility DTOs, or compatibility layers only for backward compatibility.
  Update affected callers, tests, contract artifacts, and documentation in the same change, and document each
  significant consumer-visible break.
- For app HTTP APIs, `v1` names the active alpha contract. It does not promise that earlier alpha shapes stay
  available, and no parallel `/api/v2` route is added only to preserve one.
- Data safety is not relaxed. Migrations preserve or transform durable data before destructive changes and follow the
  migration gate, backup, and recovery practices.
- The compatibility promise begins at beta. From beta onward, incompatible HTTP changes need a new version segment
  and a deprecation period, as [API versioning](../API_VERSIONING.md) describes.

## Consequences

- The active source tree carries one implementation per contract, without dead compatibility paths.
- Every alpha consumer, including the repository's own web apps and tests, must move with a breaking change in the same
  pull request.
- Security fixes apply to the current `main` only until a stable release or release branch exists; `SECURITY.md`
  changes when that happens.

## Alternatives Considered

1. **Keep earlier alpha contracts available behind versioned routes.** Rejected: there is no consumer to protect, and
   the parallel routes and DTOs would need tests and maintenance.
2. **Promise compatibility from the first alpha.** Rejected: early contracts need room for correction before a support
   promise.
3. **One version for the application and every package.** Rejected: SharedKernel packages and the application have
   different compatibility surfaces and different owners.

## Links

- [ADR Index](../ARCHITECTURE_DECISIONS.md)
- [API versioning](../API_VERSIONING.md)
- [API compatibility](../API_COMPATIBILITY.md)
- [Security policy](../../SECURITY.md)
