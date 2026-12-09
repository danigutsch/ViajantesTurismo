using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Sends bounded Gallery operations reads to the Catalog management API.</summary>
public sealed class CatalogGalleryOperationsApiClient(HttpClient httpClient) : ICatalogGalleryOperationsApiClient
{
    private const string GalleryRoute = "/api/v1/catalog/operations/gallery";

    private static readonly CatalogToursApiClientJsonContext PlacementJson = new(
        new JsonSerializerOptions(JsonSerializerDefaults.Web) { RespectRequiredConstructorParameters = true });

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> Read(Guid catalogTourId, long sequence, CancellationToken ct) =>
        await ReadPlacement($"{GalleryRoute}/{catalogTourId:D}/placements/{sequence.ToString(CultureInfo.InvariantCulture)}",
            placement => placement.CatalogTourId == catalogTourId && placement.Sequence == sequence, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> ReadDiagnostics(Guid catalogTourId, long sequence, CancellationToken ct) =>
        await ReadPlacement($"{GalleryRoute}/{catalogTourId:D}/placements/{sequence.ToString(CultureInfo.InvariantCulture)}/diagnostics",
            placement => placement.CatalogTourId == catalogTourId && placement.Sequence == sequence, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> ReadByOriginalWake(Guid eventId, CancellationToken ct) =>
        await ReadPlacement($"{GalleryRoute}/original-wakes/{eventId:D}/placement", placement => placement.IntentId == eventId, ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>>> ReadPendingWakesByWorkflow(Guid workflowCorrelationId, CancellationToken ct) =>
        await Send($"{GalleryRoute}/workflows/{workflowCorrelationId:D}/pending-wakes", PlacementJson.IReadOnlyListCatalogGalleryPendingWakeDeliveryDto,
            static wakes => wakes.Count <= CatalogGalleryPendingWakeDeliveryDto.MaximumPerPlacement
                && wakes.All(static wake => wake is not null && wake.EventId != Guid.Empty)
                && wakes.Select(static wake => wake.EventId).Distinct().Count() == wakes.Count,
            "Catalog Gallery response contained invalid pending wake metadata.", ct).ConfigureAwait(false);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetCatalogGalleryRetryHealthDto>> GetRetryHealth(CancellationToken ct) =>
        await Send($"{GalleryRoute}/retry-health", PlacementJson.GetCatalogGalleryRetryHealthDto,
            static health => health.DuePlacementCount >= 0 && (health.DuePlacementCount > 0) == health.OldestDueAt.HasValue,
            "Catalog Gallery response contained invalid retry health metadata.", ct).ConfigureAwait(false);

    private async Task<HttpOutcome<GetCatalogGalleryPlacementStatusDto>> ReadPlacement(
        string path, Func<GetCatalogGalleryPlacementStatusDto, bool> matchesRequest, CancellationToken ct) =>
        await Send(path, PlacementJson.GetCatalogGalleryPlacementStatusDto,
            placement => placement.CatalogTourId != Guid.Empty
                && placement.Sequence > 0
                && placement.IntentId != Guid.Empty
                && Enum.IsDefined(placement.Status)
                && matchesRequest(placement),
            "Catalog Gallery response contained invalid placement metadata.", ct).ConfigureAwait(false);

    private async Task<HttpOutcome<TValue>> Send<TValue>(
        string path, JsonTypeInfo<TValue> json, Func<TValue, bool> validateValue, string invalidValueMessage, CancellationToken ct)
    {
        // Preserve the client hint for rejected values and the mapper's normal diagnostics for decoding and transport failures.
        var rejected = false;
        var uri = new Uri(path, UriKind.Relative);
        var outcome = await HttpOutcomeMapper.Send(httpClient, new HttpRequestMessage(HttpMethod.Get, uri),
            HttpStatusCode.OK, json, CatalogToursApiClientJsonContext.Default.ContractValidationProblemDto,
            validateValue: value =>
            {
                var accepted = validateValue(value);
                rejected = !accepted;
                return accepted;
            }, ct).ConfigureAwait(false);
        return rejected
            ? outcome with
            {
                Message = invalidValueMessage
            }
            : outcome;
    }
}
