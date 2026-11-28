using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Sends versioned requests to the Catalog photo credit endpoints.</summary>
public sealed class CatalogPhotoCreditsApiClient(HttpClient httpClient) : ICatalogPhotoCreditsApiClient
{
    private static readonly CatalogToursApiClientJsonContext Json = CatalogToursApiClientJsonContext.Default;

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct) =>
        Send(new HttpRequestMessage(HttpMethod.Get, CreditUri(imageId)), ct);

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(Guid imageId, CatalogPhotoCreditDto credit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);
        return Send(new HttpRequestMessage(HttpMethod.Put, CreditUri(imageId))
        {
            Content = JsonContent.Create(credit, Json.CatalogPhotoCreditDto)
        }, ct);
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, CancellationToken ct) =>
        Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/approve")), ct);

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, CancellationToken ct) =>
        Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/publish")), ct);

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, CancellationToken ct) =>
        Send(new HttpRequestMessage(HttpMethod.Post, CreditUri(imageId, "/withdraw")), ct);

    private Task<HttpOutcome<CatalogPhotoCreditReviewDto>> Send(HttpRequestMessage request, CancellationToken ct) =>
        HttpOutcomeMapper.Send(httpClient, request, HttpStatusCode.OK, Json.CatalogPhotoCreditReviewDto, Json.ContractValidationProblemDto, ct);

    private static Uri CreditUri(Guid imageId, string suffix = "") => new($"/api/v1/catalog/media/images/{imageId:D}/credit{suffix}", UriKind.Relative);
}
