# AGENTS.md

Instructions for files under `src/ViajantesTurismo.AppHost/`.

## Scope and precedence

- Applies to all files under `src/ViajantesTurismo.AppHost/`.
- If instructions conflict with a higher-level `AGENTS.md`, follow this file for AppHost orchestration work.

## Resource naming

- Application resource names must come from `ResourceNames` in `src/ViajantesTurismo.Resources/`.
- Optional reusable hosting libraries may provide their own resource-name defaults when AppHost does
  not need app-specific names, for example `SharedKernel.Aspire.Hosting.Grafana`.
- Never hardcode resource name strings inline in AppHost orchestration code; every resource and parameter name comes from `ResourceNames`.

## Resource declaration order

Declare resources in dependency order:

1. Infrastructure resources (database, cache)
2. Migration/setup services
3. Backend API services
4. Frontend/web services

## WaitFor and WaitForCompletion

- Use `.WaitFor(resource)` when a service needs the dependency to be running before start.
- Use `.WaitForCompletion(resource)` when a service must wait for a dependency to finish cleanly (for example, EF Core migrations).
- Services that depend on fully migrated state should wait for migration completion.

## Health checks and endpoints

- Register `.WithHttpHealthCheck("/health")` for every HTTP project resource.
- Only the frontend web projects (`ResourceNames.WebApp`, `ResourceNames.PublicWebApp`) and the Keycloak identity provider
  container (`ResourceNames.IdentityProvider`, which browsers must reach for sign-in) expose external endpoints with
  `.WithExternalHttpEndpoints()`.
- Backend and infrastructure services should stay internal and use service discovery.

## Service references and dev tooling

- Use `.WithReference(resource)` for connection strings and service discovery injection.
- Attach dev tooling with companion methods where applicable (`.WithPgWeb()`, `.WithRedisInsight()`).
- Keep optional or tool-specific resource wiring in focused extension files when it would otherwise
  clutter `AppHost.cs`.
- Document opt-in resources in `src/ViajantesTurismo.AppHost/README.md` and the owning feature docs.

## New integrations

Before adding a new integration:

1. List available integrations.
2. Read integration docs.
3. Prefer versions compatible with the repo Aspire AppHost SDK.
4. Add required package references to the AppHost project.

## References

- `AGENTS.md` (repository root)
- `docs/CODING_GUIDELINES.md`
- `docs/ARCHITECTURE_DECISIONS.md`
