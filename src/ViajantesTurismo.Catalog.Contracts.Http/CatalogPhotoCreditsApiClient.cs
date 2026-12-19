using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Sends versioned requests to the Catalog photo credit endpoints.</summary>
public sealed class CatalogPhotoCreditsApiClient(HttpClient httpClient) : ICatalogPhotoCreditsApiClient
{
    private static readonly CatalogToursApiClientJsonContext Json = CatalogToursApiClientJsonContext.Default;

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct) =>
        await Send(new HttpRequestMessage(HttpMethod.Get, CreditUri(imageId)), entityTag: null, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(
        Guid imageId, CatalogPhotoCreditDto credit, string? entityTag, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);

        var requestUri = CreditUri(imageId);
        var request = new HttpRequestMessage(HttpMethod.Put, requestUri)
        {
            Content = JsonContent.Create(credit, Json.CatalogPhotoCreditDto)
        };
        var outcome = await Send(request, entityTag, ct).ConfigureAwait(false);

        // WHY: A first credit needs no entity tag, so both answers say that the photo has a credit by now.
        var alreadyRecorded = entityTag is null
            && (outcome.Kind == HttpOutcomeKind.PreconditionRequired || outcome.ProblemCode == ApiProblemCodes.ConcurrencyConflict);
        return alreadyRecorded ? outcome with
        {
            Kind = HttpOutcomeKind.Conflict,
            Location = requestUri
        } : outcome;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/approve")), entityTag, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/publish")), entityTag, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/withdraw")), entityTag, ct).ConfigureAwait(false);

    private async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> Send(HttpRequestMessage request, string? entityTag, CancellationToken ct)
    {
        if (entityTag is not null)
        {
            request.Headers.IfMatch.ParseAdd(entityTag);
        }

        return await HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.OK, Json.CatalogPhotoCreditReviewDto, Json.ContractValidationProblemDto, ct).ConfigureAwait(false);
    }

    private static Uri CreditUri(Guid imageId, string suffix = "") => new($"/api/v1/catalog/media/images/{imageId:D}/credit{suffix}", UriKind.Relative);
}
