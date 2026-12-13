# Generated diagram inventory

The architecture diagrams that the repository generates, with the source and the refresh path of each.
Generate a diagram only from stable repository sources, and never imply metadata that the code does not
expose.

| Area | Source of truth | Output | Refresh and check path |
| --- | --- | --- | --- |
| System overview | Curated block in `docs/architecture/generated-diagrams.json`. | `system-overview.md` | `dotnet docs` through the existing diagram refresh path. |
| Project dependencies | `*.csproj` project references. | `boundaries-and-dependencies.md` | Same generator config. |
| AppHost runtime wiring | `src/ViajantesTurismo.AppHost/AppHostComposition.cs`. | `runtime-wiring-and-deployment.md` | Same generator config. |
| CI main workflow | `.github/workflows/ci.yml` jobs and `needs`. | `ci-validation-flows.md` | Same generator config. |
| Supplemental workflows | `.github/workflows/*.yml` workflow names. | `ci-validation-flows.md` | Same generator config. |
| Minimal API endpoints | `MapGet`, `MapPost`, `MapPut`, `MapPatch`, and `MapDelete` declarations. | `generated-endpoint-route-map.md` | Same generator config; stale output fails the existing lint path. |
| Events and messages | Integration-event contracts, event creation sites, consumer registrations, and handlers. | `generated-event-message-flow-map.md` | Same generator config; missing metadata is shown as missing. |
| Data store ownership | [Architecture metadata](architecture-metadata.json). | `data-ownership.md` | Repository architecture CLI and architecture tests. |
| Machine-readable architecture facts | Stable fact markers plus configured C# switches, registrations, and required invocations. | `FLOWS.md` and the documentation index. | `dotnet docs check` in the CI Lint job. |
| Mediator workflows | The dispatch graph that the mediator generator emits for Admin.Api. | `generated-mediator-topology.md` | `dotnet docs` with `docs/architecture/mediator-topology.json`, after a build with `-p:GenerateMediatorTopology=true`. |

## Validation

The CI Lint job checks generated diagram drift. Run the same check locally to get the stale file list:

```text
dotnet docs verify --config docs/architecture/generated-diagrams.json
```

Refresh with `dotnet docs generate --config docs/architecture/generated-diagrams.json`.

## Adding a diagram

Use the pinned .NET documentation tool. Do not add Python, npm, MSBuild targets or scripts for diagrams.
Change the SharedKernel documentation renderer or the mediator generator in SharedKernel, and adopt both
together through the [reviewed candidate workflow](../sharedkernel/development.md).
