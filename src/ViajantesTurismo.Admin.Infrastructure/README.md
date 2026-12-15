# ViajantesTurismo.Admin.Infrastructure

Data access layer implementing repositories and database operations with Entity Framework Core.

## Purpose

Persistence layer managing database operations, migrations, and Development-only data initialization.
Implements repository patterns for domain entities.

## Components

### DbContext

- **AdminWriteDbContext**: EF Core write context for the Admin aggregates and their stores; it implements `IUnitOfWork` for
  transactional operations
- **AdminReadDbContext**: Read context behind `QueryService`
- Entity configurations set up relationships and constraints

### Repositories

- **TourStore** and **CustomerStore**: Implement the domain ports `ITourStore` and `ICustomerStore`
- Stores for documents, payments and payment accounts, privacy requests, staff, Branding projection, and operations
- **QueryService**: Read operations for API queries

### Development data initialization

- `DevelopmentDataInitializer` atomically inserts the complete synthetic Admin data set.
- The `ViajantesTurismo.DatabaseInitializer` host invokes it only in Development after migrations complete.

### Migrations

- Database schema versioning
- Schema evolution tracking
- Located in `Migrations/` directory

**Creating Migrations:**

```bash
# From repository root:
dotnet tool run dotnet-ef -- migrations add MigrationName \
    --project src/ViajantesTurismo.Admin.Infrastructure \
    --startup-project src/ViajantesTurismo.Admin.Infrastructure \
    --context AdminWriteDbContext
```

Use this project as both the migration project and the startup project. Its design-time factory needs
no connection string for scaffolding, so no AppHost configuration or database credentials are required. DDL the model
cannot express belongs in `AdminSchemaSql`; see the
[EF Core migration guidelines](../../docs/CODING_GUIDELINES.md#ef-core-migrations).

## Database

- **Provider**: PostgreSQL via Npgsql.EntityFrameworkCore.PostgreSQL
- **Connection**: Configured via .NET Aspire service discovery

## Dependencies

- **ViajantesTurismo.Admin.Domain**: Domain entities
- **ViajantesTurismo.Admin.Application**: Query and unit-of-work contracts implemented at the
  infrastructure boundary
- **Entity Framework Core**: ORM and migrations

External dependency adapters should stay in this project when they are Admin-specific. Reusable
adapters must follow the [SharedKernel module rules](../../docs/architecture/boundaries-and-dependencies.md#current-sharedkernel-module-map)
before moving into `SharedKernel.*`.
