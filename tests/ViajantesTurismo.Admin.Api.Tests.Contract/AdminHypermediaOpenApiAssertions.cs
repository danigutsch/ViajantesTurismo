using System.Text.Json.Nodes;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Reaches the declared responses in the Admin OpenAPI snapshots.</summary>
internal static class AdminHypermediaOpenApiAssertions
{
    /// <summary>Gets the declared operation response.</summary>
    internal static JsonNode GetResponse(JsonObject paths, string path, string method, string status) =>
        paths[path].ShouldNotBeNull()[method].ShouldNotBeNull()["responses"].ShouldNotBeNull()[status].ShouldNotBeNull();

    /// <summary>Gets the JSON response's payload schema.</summary>
    internal static JsonNode GetJsonSchema(JsonNode response) =>
        response["content"].ShouldNotBeNull()["application/json"].ShouldNotBeNull()["schema"].ShouldNotBeNull();
}
