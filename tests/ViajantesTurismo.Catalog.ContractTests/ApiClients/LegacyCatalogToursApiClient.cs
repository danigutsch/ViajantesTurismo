using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.Catalog.ContractTests.ApiClients;

/// <summary>Implements only the members the contract required before the projection and progress overloads were added.</summary>
internal sealed class LegacyCatalogToursApiClient : ICatalogToursApiClient
{
    /// <summary>Gets the original members that were called, in order.</summary>
    public List<string> Calls { get; } = [];

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogTourDto>> GetTour(Guid id, CancellationToken ct)
    {
        Calls.Add($"GetTour {id}");
        return Task.FromResult(HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound, "legacy read"));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(Guid id, UpsertCatalogTourPresentationRequest request, CancellationToken ct)
    {
        Calls.Add($"UpdatePresentation {id} {request.Slug}");
        return Task.FromResult(HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict, "legacy update"));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, CancellationToken ct)
    {
        Calls.Add($"UploadTourImage {id} {request.FileName}");
        return Task.FromResult(
            HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden, "legacy upload"));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogTourPageDto>> GetTourPage(int page, CatalogTourListSort sort, bool descending, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome> Publish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome> Unpublish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogMediaImageDto>> GenerateMediaImageAccessibilityDraft(
        Guid id, PublicMediaImageAccessibilityDraftRequest request, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogMediaImageDto[]>> GetTourImages(Guid id, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPendingImageReviewDto>> GetNextPendingReviewImage(Guid id, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogMediaImageDto>> ReviewMediaImageAccessibility(
        Guid id, PublicMediaImageAccessibilityReviewRequest request, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<PublicMediaObjectResponse?> GetMediaPreview(Guid id, int width, string format, CancellationToken ct) =>
        throw new NotSupportedException();
}
