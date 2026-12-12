using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.Http;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;

/// <summary>Catalog tours client fake whose first tour page call fails and later calls return the seeded tour.</summary>
/// <param name="tour">The tour returned once the initial failure has passed.</param>
/// <param name="initialFailureStatusCode">The status code returned by the first tour page call.</param>
internal sealed class TransientCatalogToursApiClient(
    CatalogTourDto tour,
    HttpStatusCode initialFailureStatusCode = HttpStatusCode.InternalServerError) : ICatalogToursApiClient
{
    /// <summary>Gets the number of tour page calls made so far.</summary>
    public int GetTourPageCallCount
    {
        get; private set;
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogTourPageDto>> GetTourPage(int page, CatalogTourListSort sort, bool descending, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        GetTourPageCallCount++;
        return GetTourPageCallCount == 1
            ? Task.FromResult(HttpOutcomeMapper.Status<CatalogTourPageDto>(MapKind(initialFailureStatusCode), initialFailureStatusCode))
            : Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogTourPageDto(
                [new(tour.Id, tour.Identifier, tour.Title, tour.Slug, tour.IsPublished, tour.UpdatedAt)], 1)));
    }

    /// <summary>Returns the seeded tour when its identifier matches.</summary>
    public Task<HttpOutcome<CatalogTourDto>> GetTour(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(id == tour.Id
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour)
            : NotFound<CatalogTourDto>());
    }

    /// <summary>Always reports not found.</summary>
    public Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(Guid id, UpsertCatalogTourPresentationRequest request, CancellationToken ct)
    {
        return Task.FromResult(NotFound<CatalogTourDto>());
    }

    /// <summary>Succeeds with no content without changing any state.</summary>
    public async Task<HttpOutcome> Publish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct)
    {
        return await CompletePublication(request, isPublished: true, ct);
    }

    /// <summary>Succeeds with no content without changing any state.</summary>
    public async Task<HttpOutcome> Unpublish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct)
    {
        return await CompletePublication(request, isPublished: false, ct);
    }

    private static Task<HttpOutcome> CompletePublication(
        CatalogTourPublicationRequest request,
        bool isPublished,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ct.ThrowIfCancellationRequested();
        _ = isPublished;
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.NoContent, location: null));
    }

    /// <summary>Always reports not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> GenerateMediaImageAccessibilityDraft(
        Guid id,
        PublicMediaImageAccessibilityDraftRequest request,
        string entityTag,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(NotFound<CatalogMediaImageDto>());
    }

    /// <summary>Always reports not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, IProgress<long>? progress, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(NotFound<CatalogMediaImageDto>());
    }

    /// <summary>Always reports not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> GetMediaImage(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(NotFound<CatalogMediaImageDto>());
    }

    /// <summary>Returns an empty image list.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto[]>> GetTourImages(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, Array.Empty<CatalogMediaImageDto>()));
    }

    /// <summary>Returns an empty accessibility review queue.</summary>
    public Task<HttpOutcome<CatalogPendingImageReviewDto>> GetNextPendingReviewImage(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogPendingImageReviewDto(null)));
    }

    /// <summary>Always reports not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> ReviewMediaImageAccessibility(
        Guid id,
        PublicMediaImageAccessibilityReviewRequest request,
        string entityTag,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult(NotFound<CatalogMediaImageDto>());
    }

    /// <summary>Returns no preview.</summary>
    public Task<PublicMediaObjectResponse?> GetMediaPreview(Guid id, int width, string format, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return Task.FromResult<PublicMediaObjectResponse?>(null);
    }

    private static HttpOutcome<TValue> NotFound<TValue>() =>
        HttpOutcomeMapper.Status<TValue>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);

    private static HttpOutcomeKind MapKind(HttpStatusCode statusCode)
    {
        return statusCode switch
        {
            HttpStatusCode.NotFound => HttpOutcomeKind.NotFound,
            HttpStatusCode.Unauthorized => HttpOutcomeKind.Unauthorized,
            HttpStatusCode.Forbidden => HttpOutcomeKind.Forbidden,
            HttpStatusCode.Conflict => HttpOutcomeKind.Conflict,
            _ => HttpOutcomeKind.UnexpectedStatus
        };
    }
}
