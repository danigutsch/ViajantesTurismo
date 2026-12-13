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

    /// <summary>
    /// Updates catalog tour presentation data.
    /// </summary>
    Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(Guid id, UpsertCatalogTourPresentationRequest request, CancellationToken ct);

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
    /// Gets one media image with the entity tag that a change of its accessibility text names.
    /// </summary>
    /// <param name="id">The media image identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    Task<HttpOutcome<CatalogMediaImageDto>> GetMediaImage(Guid id, CancellationToken ct);

    /// <summary>
    /// Generates AI-assisted draft accessibility text for a media image.
    /// </summary>
    /// <param name="id">The media image identifier.</param>
    /// <param name="request">The language and the context of the draft.</param>
    /// <param name="entityTag">The entity tag from the read that the draft is based on.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The image with the stored draft and its new entity tag. The status is 412 when the image has another version.</returns>
    Task<HttpOutcome<CatalogMediaImageDto>> GenerateMediaImageAccessibilityDraft(
        Guid id, PublicMediaImageAccessibilityDraftRequest request, string entityTag, CancellationToken ct);

    /// <summary>
    /// Uploads a new image for a catalog tour.
    /// </summary>
    /// <param name="id">The Catalog tour identifier.</param>
    /// <param name="request">The image content and upload metadata.</param>
    /// <param name="progress">Receives the number of bytes sent, or <see langword="null"/> when the caller does not track progress.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The uploaded image or the classified HTTP failure. A repeat with the same image identifier is a conflict with the location and the stored image.</returns>
    Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, IProgress<long>? progress, CancellationToken ct);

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
    /// <param name="id">The media image identifier.</param>
    /// <param name="request">The approved text.</param>
    /// <param name="entityTag">The entity tag from the read that the review is based on.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The stored image with its new entity tag. The status is 412 when the image has another version.</returns>
    Task<HttpOutcome<CatalogMediaImageDto>> ReviewMediaImageAccessibility(
        Guid id, PublicMediaImageAccessibilityReviewRequest request, string entityTag, CancellationToken ct);

    /// <summary>
    /// Gets an authenticated media preview stream.
    /// </summary>
    Task<PublicMediaObjectResponse?> GetMediaPreview(Guid id, int width, string format, CancellationToken ct);
}
