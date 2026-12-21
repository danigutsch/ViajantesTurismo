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
