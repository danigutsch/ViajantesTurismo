using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Net.Http.Headers;
using Microsoft.OpenApi;
using SharedKernel.AspNetCore;
using SharedKernel.BuildingBlocks;
using SharedKernel.HttpCaching.AspNetCore;
using SharedKernel.OpenApi;
using SharedKernel.Results;
using SharedKernel.Results.AspNet;
using ViajantesTurismo.Catalog.Application.PublicContent;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Resources;
using ViajantesTurismo.ServiceDefaults;

namespace ViajantesTurismo.Catalog.Api.PublicContent;

/// <summary>Maps management and published Catalog content.</summary>
internal static class CatalogPublicContentEndpoints
{
    /// <summary>Registers editable and public content routes on their respective groups.</summary>
    internal static void MapCatalogPublicContentEndpoints(this IEndpointRouteBuilder versionedApi, IEndpointRouteBuilder managementCatalog)
    {
        versionedApi.MapGet("/public/catalog/content/{**key}", GetPublicContent)
            .WithName("GetPublicContent")
            .Produces<PublicContentVariantDto>(StatusCodes.Status200OK)
            .CacheOutput(policy => policy.Expire(PublicContentHttpCache.Freshness).SetVaryByQuery(PublicContentCultureQuery.Culture).Tag(PublicContentHttpCache.Tag))
            .RequireRateLimiting(CatalogSecurityBaseline.PublicReadRateLimitPolicy)
            .AllowAnonymous();
        managementCatalog.MapGet("/public-content-overview", GetPublicContentOverviewPage)
            .WithName(nameof(GetPublicContentOverviewPage))
            .WithTags("ViajantesTurismo.Catalog.Api")
            .RequireAuthorization(CatalogAuthorization.CatalogRead);
        managementCatalog.MapGet("/public-content/{**key}", GetPublicContentForManagement)
            .WithName("GetPublicContentForManagement")
            .Produces<PublicContentDto>(StatusCodes.Status200OK)
            .WithEntityTagResponseHeader()
            .RequireAuthorization(CatalogAuthorization.CatalogRead);
        managementCatalog.MapPut("/public-content/{**key}", UpsertPublicContent)
            .WithName("UpsertPublicContent")
            .WithSummary("Creates a public content entry, or updates it when If-Match names the entity tag of its latest read.")
            .Produces(StatusCodes.Status200OK)
            .WithEntityTagResponseHeader()
            .WithIfMatchPrecondition("The entity tag of the latest read. Required for a stored entry, and omitted for a new one.")
            .AddOpenApiOperationTransformer((operation, _, _) => MakeIfMatchOptional(operation))
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireRateLimiting(CatalogSecurityBaseline.MutationRateLimitPolicy)
            .RequireAuthorization(CatalogAuthorization.CatalogWrite);
    }

    private static async Task<Ok<PublicContentOverviewPageDto>> GetPublicContentOverviewPage(
        string? page, IPublicContentStore store, CancellationToken ct) =>
        TypedResults.Ok(await store.ListOverviewPage(page, ct).ConfigureAwait(false));

    private static async Task<IResult> GetPublicContent(
        string key,
        string? culture,
        IPublicContentStore store,
        LinkGenerator routes,
        HttpContext httpContext,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            HttpCacheHeaders.SetNoStore(httpContext);
            return Results.BadRequest();
        }

        var requestedLanguage = PublicContentCultures.Resolve(culture);
        if (requestedLanguage is null)
        {
            HttpCacheHeaders.SetNoStore(httpContext);
            return Results.BadRequest();
        }

        var content = await store.GetContent(key, ct);
        if (content is null || !content.IsPubliclyVisible)
        {
            HttpCacheHeaders.SetNoStore(httpContext);
            return Results.NotFound();
        }

        if (!content.TryResolvePublicVariant(requestedLanguage, out var variant))
        {
            HttpCacheHeaders.SetNoStore(httpContext);
            return Results.NotFound();
        }

        var parameters = new RouteValueDictionary
        {
            ["key"] = content.Key,
            [PublicContentCultureQuery.Culture] = variant.Language.Value
        };
        var self = HypermediaLink.CreateGet("self", routes.GetRequiredPathByName(httpContext, nameof(GetPublicContent), parameters));
        var dto = MapVariant(variant, [self]);
        PublicContentHttpCache.SetPublicHeaders(httpContext);
        return Results.Ok(dto);
    }

    private static async Task<IResult> GetPublicContentForManagement(
        string key, IPublicContentStore store, LinkGenerator routes, HttpContext context, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return Results.BadRequest();
        }

        var content = await store.GetContent(key, ct);
        if (content is null)
        {
            return Results.NotFound();
        }

        context.Response.Headers.ETag = RecordEntityTags.Format(content.Version);
        return Results.Ok(MapPublicContent(content, routes, context));
    }

    private static async Task<Results<Ok<PublicContentDto>, BadRequest, ValidationProblem, ProblemHttpResult>> UpsertPublicContent(
        string key,
        UpsertPublicContentRequest request,
        PublicContentUpsertService service,
        PublicContentCache cache,
        LinkGenerator routes,
        HttpContext context,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return TypedResults.BadRequest();
        }

        Func<long, bool>? isExpectedVersion = null;
        if (context.Request.Headers.ContainsKey(HeaderNames.IfMatch)
            && !RecordEntityTags.TryReadIfMatch(context.Request, out isExpectedVersion, out var problem))
        {
            return problem;
        }

        var content = await service.Upsert(key, request, isExpectedVersion, ct);

        if (content.IsFailure)
        {
            return content.Status == ResultStatus.Conflict ? ToConflictProblem(content) : content.ToValidationProblem();
        }

        await cache.Invalidate();
        context.Response.Headers.ETag = RecordEntityTags.Format(content.Value.Version);
        return TypedResults.Ok(MapPublicContent(content.Value, routes, context));
    }

    private static ProblemHttpResult ToConflictProblem(Result<EditablePublicContent> content) => content.ErrorDetails?.Code switch
    {
        ApiProblemCodes.ConcurrencyConflict => RecordEntityTags.Stale(),
        ApiProblemCodes.PreconditionRequired => RecordEntityTags.Required(),
        _ => content.ToProblem()
    };

    /// <summary>A new entry has no version, so the header is required only when the entry is stored.</summary>
    private static Task MakeIfMatchOptional(OpenApiOperation operation)
    {
        foreach (var parameter in (operation.Parameters ?? []).OfType<OpenApiParameter>().Where(parameter => parameter.Name == HeaderNames.IfMatch))
        {
            parameter.Required = false;
        }

        return Task.CompletedTask;
    }

    private static PublicContentDto MapPublicContent(EditablePublicContent content, LinkGenerator routes, HttpContext context)
    {
        var values = new RouteValueDictionary { ["key"] = content.Key };
        var dto = new PublicContentDto
        {
            Links =
            [
                HypermediaLink.CreateGet("self", routes.GetRequiredPathByName(context, nameof(GetPublicContentForManagement), values))
            ],
            Id = content.Id,
            Key = content.Key,
            SourceLanguage = content.SourceLanguage.Value,
            PublicationState = content.PublicationState.ToString()
        };

        foreach (var variant in content.Variants.OrderBy(variant => SupportedCultureOrder(variant.Language)))
        {
            dto.Variants.Add(MapVariant(variant));
        }

        return dto;
    }

    private static PublicContentVariantDto MapVariant(PublicContentVariant variant, IReadOnlyList<HypermediaLink>? links = null)
    {
        return new PublicContentVariantDto
        {
            Links = links,
            Language = variant.Language.Value,
            Title = variant.Title,
            Body = variant.Body,
            SeoTitle = variant.SeoTitle,
            MetaDescription = variant.MetaDescription,
            ShareSummary = variant.ShareSummary,
            RequiresHumanReview = variant.RequiresHumanReview
        };
    }

    private static int SupportedCultureOrder(ContentCulture culture)
    {
        var cultures = PublicContentCultures.Supported.Cultures;
        for (var index = 0; index < cultures.Count; index++)
        {
            if (cultures[index] == culture)
            {
                return index;
            }
        }

        return cultures.Count;
    }
}
