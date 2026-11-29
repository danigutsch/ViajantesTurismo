using System.Reflection;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SharedKernel.HttpCaching.AspNetCore;
using ViajantesTurismo.Admin.Application;
using ViajantesTurismo.Admin.Contracts.Http;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Api.Errors;

/// <summary>Endpoints serving generated error documentation.</summary>
internal static class ErrorDocumentationEndpoints
{
    private static readonly string CatalogVersion = string.Join('.',
        typeof(ErrorDocumentationEndpoints).Module.ModuleVersionId,
        typeof(GetErrorDocumentationDto).Module.ModuleVersionId,
        typeof(IQueryService).Module.ModuleVersionId,
        typeof(TourErrors).Module.ModuleVersionId);

    /// <summary>Maps the error documentation list and lookup endpoints, requiring documentation read permission.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    public static void MapErrorDocumentationEndpoints(this WebApplication app) =>
        app.MapErrorDocumentation(ErrorDocumentationCatalog.Assemblies);

    /// <summary>Reads the catalogs of the assemblies and maps the documentation endpoints that serve them.</summary>
    /// <param name="app">The Admin API under configuration.</param>
    /// <param name="catalogAssemblies">The assemblies whose generated error catalogs are served.</param>
    /// <exception cref="InvalidOperationException">Thrown when two catalog entries share an identifier.</exception>
    internal static void MapErrorDocumentation(this WebApplication app, IEnumerable<Assembly> catalogAssemblies)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Reading while mapping stops startup when two catalogs share an identifier.
        var entries = ErrorDocumentationCatalog.Read(catalogAssemblies);
        var errorDocumentationGroup = app.MapErrorDocumentationGroup()
            .RequireAuthorization(AdminAuthorization.DocumentationRead);

        errorDocumentationGroup.MapGet("/", (HttpContext context) => GetAllErrorDocumentation(context, entries))
            .WithName("GetErrorDocumentation")
            .Produces(StatusCodes.Status304NotModified)
            .WithDescription("Retrieves generated documentation metadata for centralized error providers.")
            .WithSummary("Retrieves generated error documentation metadata.");

        errorDocumentationGroup.MapGet("/{identifier}", (HttpContext context, string identifier) =>
                GetErrorDocumentationByIdentifier(context, identifier, entries))
            .WithName("GetErrorDocumentationByIdentifier")
            .Produces(StatusCodes.Status304NotModified)
            .WithDescription("Retrieves one generated centralized error documentation entry by identifier.")
            .WithSummary("Retrieves one generated error documentation entry.");
    }

    private static Results<Ok<IReadOnlyList<GetErrorDocumentationDto>>, StatusCodeHttpResult> GetAllErrorDocumentation(
        HttpContext context, IReadOnlyList<GetErrorDocumentationDto> entries)
    {
        return IsNotModified(context, CatalogVersion)
            ? TypedResults.StatusCode(StatusCodes.Status304NotModified)
            : TypedResults.Ok(entries);
    }

    private static Results<Ok<GetErrorDocumentationDto>, NotFound<ProblemDetails>, StatusCodeHttpResult> GetErrorDocumentationByIdentifier(
        HttpContext context,
        string identifier,
        IReadOnlyList<GetErrorDocumentationDto> entries)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return MissingEntry(context, "Error documentation entry identifier was not provided.");
        }

        var entry = entries.FirstOrDefault(
            candidate => string.Equals(candidate.Identifier, identifier, StringComparison.Ordinal));

        if (entry is null)
        {
            return MissingEntry(context, "Error documentation entry was not found.");
        }

        return IsNotModified(context, $"{CatalogVersion}/{Uri.EscapeDataString(entry.Identifier)}")
            ? TypedResults.StatusCode(StatusCodes.Status304NotModified)
            : TypedResults.Ok(entry);
    }

    private static bool IsNotModified(HttpContext context, string version)
    {
        // Both 200 and 304 responses may be stored privately and must be reauthorized on reuse.
        var tag = new EntityTagHeaderValue($"\"{version}\"", isWeak: true);
        context.Response.Headers.CacheControl = "private, no-cache";
        context.Response.GetTypedHeaders().ETag = tag;

        var requestedTags = context.Request.GetTypedHeaders().IfNoneMatch;
        return requestedTags.Any(candidate => candidate == EntityTagHeaderValue.Any || tag.Compare(candidate, useStrongComparison: false));
    }

    private static NotFound<ProblemDetails> MissingEntry(HttpContext context, string detail)
    {
        HttpCacheHeaders.SetNoStore(context);
        return TypedResults.NotFound(new ProblemDetails
        {
            Title = "Error Documentation Not Found",
            Detail = detail,
            Status = StatusCodes.Status404NotFound,
        });
    }
}
