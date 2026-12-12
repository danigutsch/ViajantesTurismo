# ViajantesTurismo.ServiceDefaults

Shared service configuration and defaults for all application services.

## Purpose

Common service configurations used across API and Web projects. Provides consistent setup for telemetry, health checks,
resilience, and service discovery.

## Features

### OpenTelemetry

- Distributed tracing
- Metrics collection
- Logging integration
- ASP.NET Core instrumentation
- HTTP client instrumentation
- SharedKernel mediator custom source and meter registration (`SharedKernel.Mediator`)

### Health Checks

- `/health` - Full health check endpoint
- `/alive` - Liveness probe for orchestration
- Responses use the default status-text body only; operational guidance lives in `docs/operations/production-readiness.md`.

### Resilience

- HTTP client retry policies
- Circuit breaker patterns
- Timeout handling

- `ServiceDefaults:HealthPorts`, `ServiceDefaults:HealthHosts` and `ServiceDefaults:HealthCacheDuration` are optional deployment
  settings of SharedKernel's defaults; none is set here. See
  [health endpoint exposure](../../docs/security/security-baseline.md#health-endpoint-exposure).

### Shared visitor quotas

- `AddSharedRateLimitStore(connectionName)` registers SharedKernel's Redis fixed-window store with the application key prefix
  `vt:rate-limit:` when the connection string exists. The store adds no health check.
- Hosts add each shared policy with `AddSharedRemoteIpFixedWindowPolicy` from `SharedKernel.AspNetCore.RateLimiting`. Every replica
  spends from that store and falls back to the process-local allowance while Redis does not answer.
- Hosts keep their policy names, limits and routes. See
  [shared visitor quotas](../../docs/operations/public-visitor-deployment-validation.md#shared-visitor-quotas).

### Entity tags of stored records

- `RecordEntityTags` writes the version of a record as a strong `ETag`, reads `If-Match`, and creates the `428`, `400` and `412`
  problems with their codes. The Admin and Catalog APIs use it, so an edit answers the same way in both.

### Service Discovery

- .NET Aspire service discovery integration
- Automatic service endpoint resolution
- Outside Development a service name resolves to `https` endpoints only, unless `ServiceDefaults:AllowedServiceSchemes` lists the
  schemes. See [service-to-service schemes](../../docs/security/security-baseline.md#service-to-service-schemes).

### Startup checks owned by SharedKernel

The HTTP hosts call these extensions from `SharedKernel.AspNetCore` directly; this project adds no rule to them.

- `RequireExplicitAllowedHosts()` makes a web host fail startup outside Development while `AllowedHosts` is missing, empty or
  accepts every host, unless `Security:HostFiltering:AllowAnyHost` is `true`. See
  [host header filtering](../../docs/security/security-baseline.md#host-header-filtering).
- `AddConfiguredTrustedForwardedHeaders()` makes a web host with a remote-address rate-limit policy fail startup outside
  Development until `Security:ForwardedHeaders` lists a trusted proxy or network, or `DirectClientConnections` is `true`. See
  [client address trust](../../docs/security/security-baseline.md#client-address-trust).

## Usage

```csharp
using PandaBear.ServiceDefaults;
using ViajantesTurismo.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddApplicationDefaults(ViajantesTurismoServiceDefaults.Configure)
    .AddViajantesTurismoTelemetry();

var app = builder.Build();
app.MapHealthEndpoints();
```

## Dependencies

- **.NET Aspire**: Service defaults and discovery
- **OpenTelemetry**: Observability
- **Microsoft.Extensions.Http.Resilience**: HTTP resilience
- **PandaBear.SharedKernel.AspNetCore.RateLimiting.Redis**: the shared visitor quota store
