using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;

/// <summary>An Admin tour with its projected and published Catalog tour.</summary>
/// <param name="AdminTour">The tour created through the Admin API.</param>
/// <param name="CatalogTour">The Catalog tour projected from the Admin tour, before publication.</param>
/// <param name="Published">The Catalog tour reloaded after publication.</param>
internal sealed record PublishedCatalogTour(GetTourDto AdminTour, CatalogTourDto CatalogTour, CatalogTourDto Published);
