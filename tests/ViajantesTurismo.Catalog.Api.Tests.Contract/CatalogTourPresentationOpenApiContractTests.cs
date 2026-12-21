namespace ViajantesTurismo.Catalog.Api.Tests.Contract;

/// <summary>
/// Verifies the public and management HTTP contracts for Catalog tour presentation.
/// </summary>
public sealed class CatalogTourPresentationOpenApiContractTests
{
    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Public_tour_contracts_separate_summary_and_details_from_management_fields()
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot("public-catalog");
        var paths = document.ShouldHaveObject("paths");
        var schemas = document.ShouldHaveObject("components").ShouldHaveObject("schemas");
        var listSchema = paths.ShouldHaveObject("/api/v1/public/catalog/tours/browse/page")
            .ShouldHaveObject("get")
            .ShouldHaveObject("responses")
            .ShouldHaveObject("200")
            .ShouldHaveObject("content")
            .ShouldHaveObject("application/json")
            .ShouldHaveObject("schema");
        var detailsSchema = paths.ShouldHaveObject("/api/v1/public/catalog/tours/{slug}")
            .ShouldHaveObject("get")
            .ShouldHaveObject("responses")
            .ShouldHaveObject("200")
            .ShouldHaveObject("content")
            .ShouldHaveObject("application/json")
            .ShouldHaveObject("schema");

        // Act
        var listReference = listSchema.ShouldHaveString("$ref");
        var pageReference = detailsSchema.ShouldHaveString("$ref");
        var listProperties = schemas.ShouldHaveObject("PublishedTourPageDto").ShouldHaveObject("properties");
        var pageProperties = schemas.ShouldHaveObject("PublishedTourDetailsPageDto").ShouldHaveObject("properties");
        var summaryReference = listProperties.ShouldHaveObject("tours").ShouldHaveObject("items").ShouldHaveString("$ref");
        var detailsReference = pageProperties.ShouldHaveObject("tour").ShouldHaveString("$ref");
        var summaryProperties = schemas.ShouldHaveObject("TourSummaryDto").ShouldHaveObject("properties");
        var detailsProperties = schemas.ShouldHaveObject("TourDetailsDto").ShouldHaveObject("properties");

        // Assert
        paths.ContainsKey("/api/v1/public/catalog/tours").ShouldBeFalse();
        paths.ContainsKey("/api/v1/public/catalog/tours/{slug}/photo-page").ShouldBeFalse();
        listReference.ShouldBe("#/components/schemas/PublishedTourPageDto");
        pageReference.ShouldBe("#/components/schemas/PublishedTourDetailsPageDto");
        summaryReference.ShouldBe("#/components/schemas/TourSummaryDto");
        detailsReference.ShouldBe("#/components/schemas/TourDetailsDto");
        summaryProperties.ContainsKey("links").ShouldBeTrue();
        detailsProperties.ContainsKey("links").ShouldBeTrue();
        summaryProperties.ContainsKey("summary").ShouldBeTrue();
        detailsProperties.ContainsKey("description").ShouldBeTrue();
        detailsProperties.ContainsKey("itinerary").ShouldBeTrue();
        detailsProperties.ContainsKey("seoTitle").ShouldBeTrue();
        detailsProperties.ContainsKey("seoDescription").ShouldBeTrue();
        foreach (var managementProperty in new[] { "id", "adminTourId", "identifier", "isPublished", "version" })
        {
            summaryProperties.ContainsKey(managementProperty).ShouldBeFalse();
            detailsProperties.ContainsKey(managementProperty).ShouldBeFalse();
        }
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Management_tour_mutations_document_not_found_and_conflict_responses()
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot("catalog");
        var paths = document.ShouldHaveObject("paths");
        var mutationPaths = new[]
        {
            "/api/v1/catalog/tours/{id}/presentation",
            "/api/v1/catalog/tours/{id}/publish",
            "/api/v1/catalog/tours/{id}/unpublish"
        };

        // Act
        var responses = mutationPaths
            .Select(path => paths.ShouldHaveObject(path)
                .ShouldHaveSingleItem().Value.ShouldNotBeNull()
                .ShouldHaveObject("responses"))
            .ToArray();

        // Assert
        paths.ContainsKey("/api/v1/catalog/tours").ShouldBeFalse();
        paths.ContainsKey("/api/v1/catalog/tours/page").ShouldBeTrue();
        foreach (var response in responses)
        {
            response.ContainsKey("202").ShouldBeTrue();
            response.ContainsKey("404").ShouldBeTrue();
            response.ContainsKey("409").ShouldBeTrue();
            response.ShouldHaveObject("202").ShouldHaveObject("headers").ShouldHaveNode("Location");
        }
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Management_tour_contract_requires_a_positive_version()
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot("catalog");
        var schema = document.ShouldHaveObject("components").ShouldHaveObject("schemas").ShouldHaveObject("CatalogTourDto");

        // Act
        var required = schema.ShouldHaveStrings("required");
        var version = schema.ShouldHaveObject("properties").ShouldHaveObject("version");

        // Assert
        required.ShouldContain("version");
        version.ShouldHaveNode("minimum").GetValue<long>().ShouldBe(1);
    }

    [Theory]
    [InlineData("CatalogTourPublicationRequest")]
    [InlineData("UpsertCatalogTourPresentationRequest")]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.DriftGuardCategory)]
    [Trait(SharedKernel.Testing.TestTraitNames.SurfaceName, SharedKernel.Testing.TestTraitValues.OpenApiSurface)]
    public void Management_tour_mutation_requests_require_a_positive_expected_version(string schemaName)
    {
        // Arrange
        var document = CatalogOpenApiSnapshots.CreateSnapshotSet().GetCanonicalSnapshot("catalog");
        var schema = document.ShouldHaveObject("components").ShouldHaveObject("schemas").ShouldHaveObject(schemaName);

        // Act
        var required = schema.ShouldHaveStrings("required");
        var expectedVersion = schema.ShouldHaveObject("properties").ShouldHaveObject("expectedVersion");

        // Assert
        required.ShouldContain("expectedVersion");
        expectedVersion.ShouldHaveNode("minimum").GetValue<long>().ShouldBe(1);
    }
}
