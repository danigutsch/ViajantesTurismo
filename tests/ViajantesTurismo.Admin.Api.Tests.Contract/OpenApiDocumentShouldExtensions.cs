using Microsoft.OpenApi;

namespace ViajantesTurismo.Admin.Api.Tests.Contract;

/// <summary>Expectations on a generated OpenAPI document.</summary>
internal static class OpenApiDocumentShouldExtensions
{
    /// <summary>Expects the document to describe every route.</summary>
    /// <param name="document">The document.</param>
    /// <param name="routes">The routes.</param>
    public static void ShouldHavePaths(this OpenApiDocument document, params string[] routes)
    {
        foreach (var route in routes)
        {
            document.Paths.Keys.ShouldContain(route);
        }
    }

    /// <summary>Expects the document to describe a POST operation at the path, and returns it.</summary>
    /// <param name="document">The document.</param>
    /// <param name="path">The route.</param>
    /// <returns>The POST operation.</returns>
    public static OpenApiOperation ShouldHavePostOperation(this OpenApiDocument document, string path)
    {
        var operations = document.Paths[path].Operations.ShouldNotBeNull();
        operations.TryGetValue(HttpMethod.Post, out var operation).ShouldBeTrue();
        return operation.ShouldNotBeNull();
    }

    /// <summary>Expects the document to describe a POST operation at the path that takes a multipart/form-data body, and returns its schema.</summary>
    /// <param name="document">The document.</param>
    /// <param name="path">The route.</param>
    /// <returns>The schema of the multipart body.</returns>
    public static OpenApiSchema ShouldHaveMultipartSchema(this OpenApiDocument document, string path)
    {
        var operation = document.ShouldHavePostOperation(path);
        var content = operation.RequestBody.ShouldNotBeNull().Content.ShouldNotBeNull();
        return (content["multipart/form-data"].Schema as OpenApiSchema).ShouldNotBeNull();
    }

    /// <summary>Expects the document to describe none of the routes.</summary>
    /// <param name="document">The document.</param>
    /// <param name="routes">The routes.</param>
    public static void ShouldNotHavePaths(this OpenApiDocument document, params string[] routes)
    {
        foreach (var route in routes)
        {
            document.Paths.Keys.ShouldNotContain(route);
        }
    }
}
