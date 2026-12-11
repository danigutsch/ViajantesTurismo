# Admin OpenAPI Artifacts

This folder contains the canonical generated OpenAPI boundary artifacts for Admin.

Current boundary files:

- `tours.openapi.json`
- `customers.openapi.json`
- `bookings.openapi.json`
- `documents.openapi.json`
- `payment-accounts.openapi.json`
- `v1.openapi.json`

Ownership rules:

- Source metadata lives in `src/ViajantesTurismo.Admin.Api`.
- The refresh build generates intermediate documents under `OpenApi/.generated/`.
- After a locked restore, `dotnet ci openapi` starts the trusted document generator with a minimal environment. It preserves
  authorization metadata without registering JWT/OIDC; normal application runs stay fail-closed.
- The generator's `OpenApiGeneration` host environment comes from the `OpenApiGenerationEnvironment` MSBuild property,
  which the `PandaBear.SharedKernel.OpenApi` package sets; `dotnet ci openapi` does not set an environment name.
- CI drift checks can generate only intermediate documents with:

  ```bash
  dotnet ci openapi generate --target admin
  ```

- Refresh the committed canonical artifacts intentionally with:

  ```bash
  dotnet ci openapi refresh --target admin
  ```

- `OpenApi/.generated/` is intermediate output only.
- The renamed `*.openapi.json` files in this folder are the canonical contract artifacts for consumers and contract tests.
