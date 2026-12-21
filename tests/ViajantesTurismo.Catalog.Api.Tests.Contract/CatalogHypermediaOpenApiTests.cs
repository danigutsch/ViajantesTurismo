namespace ViajantesTurismo.Catalog.Api.Tests.Contract;

/// <summary>Guards the hypermedia schema for Catalog resource responses.</summary>
[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
public sealed class CatalogHypermediaOpenApiTests
{
    [Theory]
    [InlineData("catalog")]
    [InlineData("v1")]
    public void Public_content_overview_is_a_separate_lightweight_route(string boundary)
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot(boundary);
        var schemas = document.ShouldHaveObject("components").ShouldHaveObject("schemas");
        var paths = document.ShouldHaveObject("paths");

        // Act
        var overview = paths.ShouldHaveObject("/api/v1/catalog/public-content-overview");
        var get = overview.ShouldHaveObject("get");
        var properties = schemas.ShouldHaveObject("PublicContentOverviewItemDto").ShouldHaveObject("properties");
        var fieldNames = properties.Select(property => property.Key).Order(StringComparer.Ordinal).ToArray();

        // Assert
        get.ShouldHaveString("operationId").ShouldBe("GetPublicContentOverviewPage");
        fieldNames.ShouldBe(["key", "publicationState"]);
        paths["/api/v1/catalog/public-content/{key}"].ShouldNotBeNull();
    }

    [Theory]
    [InlineData("public-catalog", "TourSummaryDto")]
    [InlineData("public-catalog", "TourDetailsDto")]
    [InlineData("public-catalog", "PublicContentVariantDto")]
    [InlineData("catalog", "CatalogTourDto")]
    [InlineData("catalog", "PublicContentDto")]
    [InlineData("catalog", "CatalogMediaImageDto")]
    [InlineData("v1", "TourSummaryDto")]
    [InlineData("v1", "CatalogTourDto")]
    public void Catalog_resource_schemas_declare_shared_links(string boundary, string resource)
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot(boundary);
        var schemas = document.ShouldHaveObject("components").ShouldHaveObject("schemas");

        // Act
        var resourceProperties = schemas.ShouldHaveObject(resource).ShouldHaveObject("properties");
        var links = resourceProperties.ShouldHaveObject("links");
        var link = schemas.ShouldHaveObject("HypermediaLink").ShouldHaveObject("properties");
        var linkPropertyNames = link.Select(property => property.Key).Order(StringComparer.Ordinal).ToArray();

        // Assert
        links.ShouldHaveObject("items").ShouldHaveString("$ref").ShouldBe("#/components/schemas/HypermediaLink");
        linkPropertyNames.ShouldBe(["href", "method", "rel"]);
        foreach (var property in link)
        {
            property.Value.ShouldNotBeNull().ShouldHaveString("type").ShouldBe("string");
        }
    }
}
