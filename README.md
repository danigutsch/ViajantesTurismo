# ViajantesTurismo

A tourism agency application for operating and selling group bike tours around the world.

ViajantesTurismo combines Admin and Catalog APIs, management and public Blazor frontends, and
supporting services so teams can manage tours, travellers, bookings, payments, and customer-facing
tour content in one place.

## Features

- **Tours and services**: Create tour packages, itineraries, and included service bundles.
- **Customer profiles**: Store traveller details, preferences, and operational notes.
- **Booking lifecycle**: Create bookings, choose room and bike options, apply discounts,
    and move reservations through confirm, cancel, and complete flows.
- **Pricing and payments**: Support BRL, EUR, and USD pricing, room supplements, bike
    rental options, and payment status tracking.
- **Admin surfaces**: Work through a resource-oriented API and a Blazor-based web
    frontend.
- **Public website content**: Publish Catalog-backed tour listings, detail pages, galleries,
    and localized editable content for customer-facing pages.

Built with .NET 11, ASP.NET Core, Blazor Server, .NET Aspire, and PostgreSQL. See the
[architecture overview](docs/architecture/README.md) for the stack, layers, and API endpoints.

## Quick start

Prerequisites:

- The .NET SDK version pinned in `global.json`
- A container runtime for PostgreSQL ([Podman](https://podman.io/) or
  [Docker](https://www.docker.com/products/docker-desktop))

```bash
git clone https://github.com/danigutsch/ViajantesTurismo.git
cd ViajantesTurismo
bash setup-dev.sh            # on Windows: .\setup-dev.ps1
dotnet tool run aspire run
```

The setup script checks the pinned SDK, restores dependencies and local tools, and prints any
optional tools you still need. Aspire starts the services and prints the dashboard URL; API and web
endpoints are assigned dynamically. See [Development setup](docs/DEVELOPMENT_SETUP.md) for the
full tooling inventory, manual setup, and alternative run commands.

## Configuration

Local runs need no configuration: Aspire wires the services, database, and ports. Configuration
classification, naming, and validation rules are in [docs/CONFIGURATION.md](docs/CONFIGURATION.md);
AppHost parameters are in the [AppHost README](src/ViajantesTurismo.AppHost/README.md).

## Deploy

Deployment applies the migration bundles or SQL scripts that `aspire publish` writes. See
[runtime wiring and deployment mapping](docs/architecture/runtime-wiring-and-deployment.md) and
[production readiness](docs/operations/production-readiness.md).

## Documentation

- [Documentation index](docs/README.md)
- [Development setup and tooling inventory](docs/DEVELOPMENT_SETUP.md)
- [Architecture](docs/architecture/README.md) and [architecture decisions](docs/ARCHITECTURE_DECISIONS.md)
- [API client boundaries](docs/API_CLIENT_BOUNDARIES.md)
- [Test guidelines](docs/TEST_GUIDELINES.md)
- [CI overview](docs/ci/overview.md) and [CI governance](docs/ci/governance.md)
- [Production operations](docs/operations/production-readiness.md)
- Service READMEs: [AppHost](src/ViajantesTurismo.AppHost/README.md),
  [Admin API](src/ViajantesTurismo.Admin.Api/README.md),
  [Management Web](src/ViajantesTurismo.Management.Web/README.md)

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for the pull request workflow, Conventional Commits,
signed commits, build and test commands, and database migrations.

## License

See [LICENSE.txt](LICENSE.txt).
