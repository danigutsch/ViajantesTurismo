using System.Text.Json.Nodes;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>The canonical Admin OpenAPI snapshot of one named document, with named ways to reach into it.</summary>
internal sealed class CanonicalOpenApiSnapshot
{
    private readonly JsonObject document;

    private CanonicalOpenApiSnapshot(JsonObject document) => this.document = document;

    /// <summary>The path items of the document by route.</summary>
    public JsonObject Paths => document["paths"].ShouldNotBeNull().AsObject();

    /// <summary>The component schemas of the document by name.</summary>
    public JsonObject Schemas => document["components"].ShouldNotBeNull()["schemas"].ShouldNotBeNull().AsObject();

    /// <summary>Reads the canonical snapshot of a named document.</summary>
    /// <param name="documentName">The document name, for example <c>documents</c> or <c>v1</c>.</param>
    /// <returns>The snapshot.</returns>
    public static CanonicalOpenApiSnapshot Of(string documentName) =>
        new(AdminOpenApiArtifactDriftGuard.CreateSnapshotSet().GetCanonicalSnapshot(documentName).AsObject());

    /// <summary>Gives one operation of the document.</summary>
    /// <param name="path">The route.</param>
    /// <param name="method">The lower-case HTTP method.</param>
    /// <returns>The operation.</returns>
    public JsonObject Operation(string path, string method) =>
        Paths[path].ShouldNotBeNull().AsObject()[method].ShouldNotBeNull().AsObject();

    /// <summary>Gives one component schema of the document.</summary>
    /// <param name="name">The schema name.</param>
    /// <returns>The schema.</returns>
    public JsonObject Schema(string name) => Schemas[name].ShouldNotBeNull().AsObject();

    /// <summary>Gives the parameters that an operation declares, which it must declare.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The parameters.</returns>
    public static JsonObject[] ParametersOf(JsonObject operation) =>
        [.. operation["parameters"].ShouldNotBeNull().AsArray().Select(parameter => parameter.ShouldNotBeNull().AsObject())];

    /// <summary>Gives the parameters that an operation declares, or none when it declares no parameters.</summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The parameters.</returns>
    public static JsonObject[] ParametersOfOrNone(JsonObject operation) =>
        operation["parameters"] is { } parameters
            ? [.. parameters.AsArray().Select(parameter => parameter.ShouldNotBeNull().AsObject())]
            : [];

    /// <summary>Keeps the parameters that are declared in a location.</summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="location">The location, for example <c>path</c>, <c>query</c> or <c>header</c>.</param>
    /// <returns>The parameters of the location.</returns>
    public static JsonObject[] In(IEnumerable<JsonObject> parameters, string location) =>
        [.. parameters.Where(parameter => parameter["in"]?.GetValue<string>() == location)];
}
