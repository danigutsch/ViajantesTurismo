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

### Shared visitor quotas

- `AddSharedRateLimitStore(connectionName)` registers a Redis client without a health check and the shared quota store when the
  connection string exists.
- `AddSharedRemoteIpFixedWindowPolicy` adds a remote-IP fixed-window policy that every replica spends from that store and that
  falls back to the process-local allowance while Redis does not answer.
- Hosts keep their policy names, limits and routes. See
  [shared visitor quotas](../../docs/operations/public-visitor-deployment-validation.md#shared-visitor-quotas).

### Service Discovery

- .NET Aspire service discovery integration
- Automatic service endpoint resolution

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
- **Aspire.StackExchange.Redis**: the shared quota store
