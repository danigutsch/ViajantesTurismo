using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>
/// HTTP client contract for catalog tour management endpoints.
/// </summary>
public interface ICatalogToursApiClient
{
    /// <summary>Gets one ordered management page of tour summaries.</summary>
    /// <param name="page">The one-based page number.</param>
    /// <param name="sort">The selected sort field.</param>
    /// <param name="descending">Whether the selected sort field is descending.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<HttpOutcome<CatalogTourPageDto>> GetTourPage(int page, CatalogTourListSort sort, bool descending, CancellationToken ct);

    /// <summary>
    /// Gets a catalog tour by identifier.
    /// </summary>
    Task<HttpOutcome<CatalogTourDto>> GetTour(Guid id, CancellationToken ct);

    /// <summary>Gets a tour, requesting image metadata when the caller uses it.</summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="includeImages">Whether to request image metadata from a projection-aware server.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The tour read outcome.</returns>
    async Task<HttpOutcome<CatalogTourDto>> GetTour(Guid id, bool includeImages, CancellationToken ct) =>
        await GetTour(id, ct).ConfigureAwait(false);

    /// <summary>
    /// Updates catalog tour presentation data.
    /// </summary>
    Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(Guid id, UpsertCatalogTourPresentationRequest request, CancellationToken ct);

    /// <summary>Saves the presentation and controls whether the response includes image metadata.</summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="request">The new presentation and its expected version.</param>
    /// <param name="includeImages">Whether to request image metadata from a projection-aware server.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The presentation update outcome.</returns>
    async Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(
        Guid id, UpsertCatalogTourPresentationRequest request, bool includeImages, CancellationToken ct) =>
        await UpdatePresentation(id, request, ct).ConfigureAwait(false);

    /// <summary>
    /// Publishes a Catalog tour explicitly.
    /// </summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="request">The optimistic publication transition request.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<HttpOutcome> Publish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct);

    /// <summary>
    /// Unpublishes a Catalog tour explicitly.
    /// </summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="request">The optimistic publication transition request.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<HttpOutcome> Unpublish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct);

    /// <summary>
    /// Generates AI-assisted draft accessibility text for a media image.
    /// </summary>
    Task<HttpOutcome<CatalogMediaImageDto>> GenerateMediaImageAccessibilityDraft(Guid id, PublicMediaImageAccessibilityDraftRequest request, CancellationToken ct);

    /// <summary>
    /// Uploads a new image for a catalog tour.
    /// </summary>
    async Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, IProgress<long>? progress, CancellationToken ct)
    {
        return await UploadTourImage(id, request, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets the media images linked to a catalog tour.
    /// </summary>
    Task<HttpOutcome<CatalogMediaImageDto[]>> GetTourImages(Guid id, CancellationToken ct);

    /// <summary>Gets the next pending accessibility review for a tour.</summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The outcome and the pending image, when one exists.</returns>
    Task<HttpOutcome<CatalogPendingImageReviewDto>> GetNextPendingReviewImage(Guid id, CancellationToken ct);

    /// <summary>
    /// Approves media image accessibility text.
    /// </summary>
    Task<HttpOutcome<CatalogMediaImageDto>> ReviewMediaImageAccessibility(Guid id, PublicMediaImageAccessibilityReviewRequest request, CancellationToken ct);

    /// <summary>
    /// Gets an authenticated media preview stream.
    /// </summary>
    Task<PublicMediaObjectResponse?> GetMediaPreview(Guid id, int width, string format, CancellationToken ct);

    /// <summary>
    /// Uploads a new image for a catalog tour without reporting upload progress.
    /// </summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="request">The image content and upload metadata.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The uploaded image or the classified HTTP failure.</returns>
    Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, CancellationToken ct);
}
