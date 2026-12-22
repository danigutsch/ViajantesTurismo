using SharedKernel.Testing;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract;

/// <summary>Verifies the private Catalog gallery editor contract.</summary>
public sealed class CatalogGalleryEditorOpenApiTests
{
    [Fact]
    [TestFocus(TestFocus.DriftGuard)]
    [Trait(TestTraitNames.SurfaceName, TestTraitValues.OpenApiSurface)]
    public void Editor_placement_uses_the_private_management_contract_and_returns_an_outcome_link()
    {
        // Arrange
        const string path = "/api/v1/catalog/tours/{id}/gallery-editor";
        const string optionsPath = path + "/options";
        var snapshots = CatalogOpenApiSnapshots.CreateSnapshotSet();
        var management = snapshots.GetCanonicalSnapshot("catalog");
        var managementPaths = management.ShouldHaveObject("paths");
        var publicPaths = snapshots.GetCanonicalSnapshot("public-catalog").ShouldHaveObject("paths");

        // Act
        var operations = managementPaths.ShouldHaveObject(path);
        var readResponses = operations.ShouldHaveObject("get").ShouldHaveObject("responses");
        var writeResponses = operations.ShouldHaveObject("put").ShouldHaveObject("responses");
        var acceptedHeaders = writeResponses.ShouldHaveObject("202").ShouldHaveObject("headers");
        var schemas = management.ShouldHaveObject("components").ShouldHaveObject("schemas");
        var optionsResponses = managementPaths.ShouldHaveObject(optionsPath).ShouldHaveObject("post").ShouldHaveObject("responses");
        var editorFields = schemas.ShouldHaveObject("CatalogGalleryEditorStateDto").ShouldHaveObject("properties");
        var required = schemas.ShouldHaveObject("QueueCatalogGalleryPlacementRequest").ShouldHaveStrings("required");

        // Assert
        operations.Select(operation => operation.Key).Order(StringComparer.Ordinal).ToArray().ShouldBe(["get", "put"]);
        publicPaths.ContainsKey(path).ShouldBeFalse();
        publicPaths.ContainsKey(optionsPath).ShouldBeFalse();
        optionsResponses.ContainsKey("200").ShouldBeTrue();
        optionsResponses.ContainsKey("400").ShouldBeTrue();
        optionsResponses.ContainsKey("404").ShouldBeTrue();
        editorFields.ContainsKey("canEditGallery").ShouldBeTrue();
        editorFields.ContainsKey("maximumPhotoCount").ShouldBeTrue();
        readResponses.ContainsKey("200").ShouldBeTrue();
        readResponses.ContainsKey("400").ShouldBeTrue();
        readResponses.ContainsKey("404").ShouldBeTrue();
        acceptedHeaders.ContainsKey("Location").ShouldBeTrue();
        writeResponses.ContainsKey("400").ShouldBeTrue();
        writeResponses.ContainsKey("403").ShouldBeTrue();
        writeResponses.ContainsKey("404").ShouldBeTrue();
        writeResponses.ContainsKey("409").ShouldBeTrue();
        required.Order(StringComparer.Ordinal).ToArray().ShouldBe(["acceptedPlacementSequence", "photoIds", "streamVersion"]);
    }
}
