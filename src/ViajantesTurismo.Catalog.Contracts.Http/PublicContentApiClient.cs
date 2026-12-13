using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>
/// HTTP client for public content management endpoints.
/// </summary>
public sealed class PublicContentApiClient(HttpClient httpClient) : IPublicContentApiClient
{
    private const string RoutePrefix = "/api/v1/catalog/public-content";
    private const string OverviewRoute = "/api/v1/catalog/public-content-overview";
    private static readonly PublicContentApiClientJsonContext Json = PublicContentApiClientJsonContext.Default;

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentOverviewPageDto>> GetContentPage(string? page, CancellationToken ct)
    {
        var route = page is null ? OverviewRoute : $"{OverviewRoute}?page={Uri.EscapeDataString(page)}";
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, new Uri(route, UriKind.Relative)),
            HttpStatusCode.OK,
            Json.PublicContentOverviewPageDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentDto>> GetContent(string key, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);

        var requestUri = new Uri($"{RoutePrefix}/{EscapePath(key)}", UriKind.Relative);
        return await HttpOutcomeMapper.Send(
            httpClient,
            new HttpRequestMessage(HttpMethod.Get, requestUri),
            HttpStatusCode.OK,
            Json.PublicContentDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentDto>> SaveContent(
        string key,
        UpsertPublicContentRequest request,
        string? entityTag,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(request);

        var requestUri = new Uri($"{RoutePrefix}/{EscapePath(key)}", UriKind.Relative);
        var httpRequest = new HttpRequestMessage(HttpMethod.Put, requestUri)
        {
            Content = JsonContent.Create(request, Json.UpsertPublicContentRequest)
        };
        if (entityTag is not null)
        {
            httpRequest.Headers.IfMatch.ParseAdd(entityTag);
        }

        var outcome = await HttpOutcomeMapper.Send(
            httpClient,
            httpRequest,
            HttpStatusCode.OK,
            Json.PublicContentDto,
            Json.ContractValidationProblemDto,
            ct).ConfigureAwait(false);

        // A create without an entity tag needs one when the entry is stored, so both answers say that the entry already exists.
        var alreadyExists = outcome.ProblemCode == ApiProblemCodes.AlreadyCreated
            || (entityTag is null && outcome.ProblemCode == ApiProblemCodes.PreconditionRequired);
        return alreadyExists ? outcome with
        {
            Kind = HttpOutcomeKind.Conflict,
            Location = requestUri
        } : outcome;
    }

    private static string EscapePath(string path)
    {
        return string.Join('/', path
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Uri.EscapeDataString));
    }
}
