using System.Net;
using System.Text.Json;

namespace ViajantesTurismo.Catalog.UnitTests.Endpoints;

/// <summary>Verifies the response and request details the Catalog routes add to their OpenAPI operations.</summary>
public sealed class CatalogOpenApiDocumentTests
{
    [Theory]
    [InlineData("/api/v1/catalog/tours/{id}/gallery-editor/initialize", "post", "Management gallery editor resource for the committed initialization.")]
    [InlineData("/api/v1/catalog/tours/{id}/gallery-editor", "put", "Management gallery editor resource for the accepted placement outcome.")]
    [InlineData("/api/v1/catalog/tours/{id}/presentation", "put", "Management detail resource to poll until projection completes.")]
    [InlineData("/api/v1/catalog/tours/{id}/publish", "post", "Management detail resource to poll until projection completes.")]
    [InlineData("/api/v1/catalog/tours/{id}/unpublish", "post", "Management detail resource to poll until projection completes.")]
    public async Task Accepted_tour_mutations_document_the_location_to_poll(string path, string method, string description)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri("/openapi/catalog.json", UriKind.Relative), ct);
        var document = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var location = document.GetProperty("paths").GetProperty(path).GetProperty(method)
            .GetProperty("responses").GetProperty("202").GetProperty("headers").GetProperty("Location");
        location.GetProperty("description").GetString().ShouldBe(description);
        location.GetProperty("schema").GetProperty("type").GetString().ShouldBe("string");
    }

    [Fact]
    public async Task Image_upload_documents_the_file_and_alternative_text_as_required()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CatalogTourEndpointScenario.Create(published: false, ct);
        using var client = scenario.CreateClient();

        // Act
        var document = await client.GetFromJsonAsync<JsonElement>(new Uri("/openapi/catalog.json", UriKind.Relative), ct);

        // Assert
        var schema = document.GetProperty("paths").GetProperty("/api/v1/catalog/tours/{id}/images").GetProperty("post")
            .GetProperty("requestBody").GetProperty("content").GetProperty("multipart/form-data").GetProperty("schema");
        var required = schema.TryGetProperty("$ref", out var reference)
            ? document.GetProperty("components").GetProperty("schemas")
                .GetProperty(reference.GetString()!.Split('/')[^1]).GetProperty("required")
            : schema.GetProperty("required");
        required.EnumerateArray().Select(name => name.GetString()).ShouldContain("file");
        required.EnumerateArray().Select(name => name.GetString()).ShouldContain("altText");
    }
}
