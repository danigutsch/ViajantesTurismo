using ViajantesTurismo.Catalog.Api;
using ViajantesTurismo.Catalog.Application;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Verifies that each Catalog assembly marker points at the assembly that holds its layer's types.</summary>
public sealed class CatalogAssemblyMarkerTests
{
    [Fact]
    public void Layer_markers_expose_the_assembly_of_their_own_layer()
    {
        // Act
        var domain = CatalogDomainMarker.Assembly;
        var application = CatalogApplicationMarker.Assembly;
        var infrastructure = CatalogInfrastructureMarker.Assembly;
        var contracts = CatalogContractsMarker.Assembly;
        var api = new CatalogApiEntryPoint().Assembly;

        // Assert
        domain.ShouldBe(typeof(CatalogTour).Assembly);
        application.ShouldBe(typeof(CatalogTourPresentationService).Assembly);
        infrastructure.ShouldBe(typeof(CatalogDbContext).Assembly);
        contracts.ShouldBe(typeof(CatalogTourDto).Assembly);
        api.ShouldBe(typeof(CatalogAuthorization).Assembly);
    }

    [Fact]
    public void OpenApi_document_names_cover_both_boundaries_and_the_current_version()
    {
        // Act
        var names = CatalogOpenApiDocuments.OpenApiDocumentNames;

        // Assert
        names.ShouldBe(["catalog", "public-catalog", CatalogOpenApiDocuments.CurrentApiVersion.OpenApiDocumentName]);
    }
}
