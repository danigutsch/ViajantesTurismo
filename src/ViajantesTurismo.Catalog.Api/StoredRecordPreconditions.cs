using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;
using SharedKernel.OpenApi;

namespace ViajantesTurismo.Catalog.Api;

/// <summary>Describes a <c>PUT</c> that creates a record, or updates the version that <c>If-Match</c> names.</summary>
internal static class StoredRecordPreconditions
{
    /// <summary>Documents <c>If-Match</c> and its problem answers. A new record has no version, so the header is optional.</summary>
    /// <param name="route">The route.</param>
    /// <param name="description">What the header has to name, and when.</param>
    public static RouteHandlerBuilder WithIfMatchForStoredRecord(this RouteHandlerBuilder route, string description) => route
        .WithIfMatchPrecondition(description)
        .AddOpenApiOperationTransformer((operation, _, _) => MakeIfMatchOptional(operation));

    private static Task MakeIfMatchOptional(OpenApiOperation operation)
    {
        foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>().Where(parameter => parameter.Name == HeaderNames.IfMatch))
        {
            parameter.Required = false;
        }

        return Task.CompletedTask;
    }
}
