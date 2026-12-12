# ViajantesTurismo.Resources

Shared resource name constants for .NET Aspire service discovery.

## Purpose

Centralized resource names used across all projects for service discovery and configuration. Ensures consistent naming
in Aspire orchestration.

## Constants

- **Cache**: Redis cache resource (`"cache"`)
- **DatabaseServer**: PostgreSQL server (`"database-server"`)
- **Database**: Application database (`"database"`)
- **Api**: Admin API service (`"api"`)
- **WebApp**: Blazor web application (`"web-app"`)
- **PublicWebApp**: Public Blazor web application (`"public-web-app"`)
- **MigrationService**: Migration service (`"migration"`)
- **AdminPerformanceSmoke**: Optional Admin k6 smoke resource (`"admin-performance-smoke"`)
- **IntegrationEventConsumerLimits.MaxConsumeAttempts**: Failed attempts before a transport consumer poisons a
  message (`10`), shared by the Admin and Catalog consumers
- **ApiProblemCodes**: The `code` member of a 409 problem, the `already_created` value of a repeated create, and the
  request option that hands the code to an API client

## Usage

```csharp
builder.Services.AddHttpClient<ApiClient>(client =>
    client.BaseAddress = new Uri($"https+http://{ResourceNames.Api}"));

builder.AddRedisOutputCache(ResourceNames.Cache);
```

## Dependencies

No package or project dependencies.
