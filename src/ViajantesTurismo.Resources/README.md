# ViajantesTurismo.Resources

Shared resource name constants for .NET Aspire service discovery.

## Purpose

Centralized resource names used across all projects for service discovery and configuration. Ensures consistent naming
in Aspire orchestration.

## Constants

- **Cache**: Redis cache resource (`"cache"`)
- **DatabaseServer**: PostgreSQL server (`"database-server"`)
- **AdminDatabase**, **CatalogDatabase**, **SecurityDatabase**: Application databases (`"admin-database"`,
  `"catalog-database"`, `"security-database"`)
- **Api**: Admin API service (`"api"`)
- **CatalogApi**, **CatalogIntegrationEventWorker**, **AdminIntegrationEventWorker**: Catalog API and the two workers
  (`"catalog-api"`, `"catalog-integration-event-worker"`, `"admin-integration-event-worker"`)
- **WebApp**: Blazor web application (`"web-app"`)
- **PublicWebApp**: Public Blazor web application (`"public-web-app"`)
- **DatabaseInitializer**: One-shot database initializer (`"database-initializer"`)
- **AdminMigrations**, **CatalogMigrations**, **BrandingMigrations**, **SecurityMigrations**: EF Core migrations of each
  context (`"admin-migrations"`, `"catalog-migrations"`, `"branding-migrations"`, `"security-migrations"`)
- **AdminPerformanceSmoke**: Optional Admin k6 smoke resource (`"admin-performance-smoke"`)
- **IntegrationEventConsumerLimits.MaxConsumeAttempts**: Failed attempts before a transport consumer poisons a
  message (`10`), shared by the Admin and Catalog consumers
- **ApiProblemCodes**: The `code` member of a problem response and the values that a client reads, such as the
  `already_created` of a repeated create

## Usage

```csharp
builder.Services.AddHttpClient<ApiClient>(client =>
    client.BaseAddress = new Uri($"https+http://{ResourceNames.Api}"));

builder.AddRedisOutputCache(ResourceNames.Cache);
```

## Dependencies

No package or project dependencies.
