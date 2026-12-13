using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Configurable in-memory fake of the catalog tours API client that records requests for page tests.</summary>
internal sealed class FakeCatalogToursApiClient : ICatalogToursApiClient
{
    /// <summary>Tours returned by reads and mutated by presentation and publication updates.</summary>
    public CatalogTourDto[] Tours { get; set; } = [];

    /// <summary>When true, tour reads return a transport failure.</summary>
    public bool ThrowOnGetTours
    {
        get; set;
    }

    /// <summary>When set, presentation updates and accessibility reviews return a validation problem built from it.</summary>
    public ContractValidationException? ValidationException
    {
        get; set;
    }

    /// <summary>When set, publish and unpublish return a validation problem built from it.</summary>
    public ContractValidationException? PublicationValidationException
    {
        get; set;
    }

    /// <summary>When set, image uploads return a validation problem carrying these server-supplied errors.</summary>
    public IReadOnlyDictionary<string, string[]>? UploadValidationErrors
    {
        get; set;
    }

    /// <summary>When set, presentation updates return a conflict with this problem code.</summary>
    public string? UpdateConflictCode
    {
        get; set;
    }

    /// <summary>When true, presentation updates return a transport failure outcome.</summary>
    public bool FailTransportOnUpdate
    {
        get; set;
    }

    /// <summary>When true, publish and unpublish return a transport failure outcome.</summary>
    public bool FailTransportOnPublication
    {
        get; set;
    }

    /// <summary>When true, presentation updates return an unexpected 202 Accepted outcome.</summary>
    public bool ThrowAcceptedOnUpdate
    {
        get; set;
    }

    /// <summary>When true, publish and unpublish return an unexpected 202 Accepted outcome.</summary>
    public bool ThrowAcceptedOnPublication
    {
        get; set;
    }

    /// <summary>Request received by the latest presentation update.</summary>
    public UpsertCatalogTourPresentationRequest? LastPresentationRequest
    {
        get; private set;
    }

    /// <summary>Request received by the latest publish or unpublish call.</summary>
    public CatalogTourPublicationRequest? LastPublicationRequest
    {
        get; private set;
    }

    /// <summary>Publication state requested by the latest publish (true) or unpublish (false) call.</summary>
    public bool? LastPublicationState
    {
        get; private set;
    }

    /// <summary>Images returned by tour image reads and replaced by accessibility reviews.</summary>
    public IReadOnlyList<CatalogMediaImageDto> Images { get; set; } = [];

    /// <summary>Gets the number of calls to the image list.</summary>
    public int GetTourImagesCallCount => Volatile.Read(ref getTourImagesRequests);

    /// <summary>Gets the number of bounded review reads.</summary>
    public int GetNextPendingReviewCallCount => Volatile.Read(ref getNextPendingReviewRequests);

    private int getNextPendingReviewRequests;

    /// <summary>When true, pending image reviews return a transport failure.</summary>
    public bool ThrowOnGetNextPendingReview
    {
        get; set;
    }

    /// <summary>When set, pending image reviews return this outcome instead of selecting from <see cref="Images"/>.</summary>
    public HttpOutcome<CatalogPendingImageReviewDto>? NextPendingReviewOutcome
    {
        get; set;
    }

    /// <summary>Image returned by accessibility draft generation, or not found when null.</summary>
    public CatalogMediaImageDto? Draft
    {
        get; set;
    }

    /// <summary>When set, accessibility draft generation returns this task instead of a computed outcome.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>>? AccessibilityDraftTask
    {
        get; set;
    }

    /// <summary>Image returned by an upload when no upload handler is set; null yields not found.</summary>
    public CatalogMediaImageDto? UploadedImage
    {
        get; set;
    }

    /// <summary>Custom upload behavior that overrides <see cref="UploadedImage"/> when set.</summary>
    public Func<Guid, CatalogTourImageUploadRequest, IProgress<long>?, CancellationToken, Task<CatalogMediaImageDto?>>? UploadTourImageHandler
    {
        get; set;
    }

    /// <summary>Tour id of the latest upload.</summary>
    public Guid? LastUploadedTourId
    {
        get; private set;
    }

    /// <summary>File name of the latest upload.</summary>
    public string? LastUploadedFileName
    {
        get; private set;
    }

    /// <summary>Content type of the latest upload.</summary>
    public string? LastUploadedContentType
    {
        get; private set;
    }

    /// <summary>Alt text of the latest upload.</summary>
    public string? LastUploadedAltText
    {
        get; private set;
    }

    /// <summary>Caption of the latest upload.</summary>
    public string? LastUploadedCaption
    {
        get; private set;
    }

    /// <summary>Cancellation token passed to the latest upload.</summary>
    public CancellationToken LastUploadCancellationToken
    {
        get; private set;
    }

    /// <summary>Number of upload calls received.</summary>
    public int UploadTourImageCallCount
    {
        get; private set;
    }

    /// <summary>Image returned by an accessibility review; falls back to the matching entry in <see cref="Images"/> when null.</summary>
    public CatalogMediaImageDto? AccessibilityReviewResult
    {
        get; set;
    }

    /// <summary>When true, accessibility reviews return not found.</summary>
    public bool ReturnNullOnAccessibilityReview
    {
        get; set;
    }

    /// <summary>When true, pending image reads after the first return a transport failure.</summary>
    public bool ThrowOnSubsequentGetNextPendingReview
    {
        get; set;
    }

    /// <summary>Media object returned by preview requests.</summary>
    public PublicMediaObjectResponse? Media
    {
        get; set;
    }

    /// <summary>When true, media preview requests throw <see cref="HttpRequestException"/>.</summary>
    public bool ThrowOnMediaPreview
    {
        get; set;
    }

    /// <summary>Gets or sets the exception a preview request throws instead of answering.</summary>
    public Exception? MediaPreviewFailure
    {
        get; set;
    }

    /// <summary>Media id of the latest preview request.</summary>
    public Guid? LastMediaId
    {
        get; private set;
    }

    /// <summary>Width of the latest preview request.</summary>
    public int? LastMediaWidth
    {
        get; private set;
    }

    /// <summary>Format of the latest preview request.</summary>
    public string? LastMediaFormat
    {
        get; private set;
    }

    /// <summary>Request received by the latest accessibility review.</summary>
    public PublicMediaImageAccessibilityReviewRequest? LastAccessibilityReviewRequest
    {
        get; private set;
    }

    private int getTourImagesRequests;

    /// <summary>Gets the page requests made by the Catalog list.</summary>
    public List<(int Page, CatalogTourListSort Sort, bool Descending)> TourPageRequests { get; } = [];

    /// <summary>Gate awaited by a single tour read before it answers.</summary>
    public Task TourReadGate { get; set; } = Task.CompletedTask;

    /// <summary>Gate awaited by a presentation save before it answers.</summary>
    public Task PresentationSaveGate { get; set; } = Task.CompletedTask;

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogTourPageDto>> GetTourPage(int page, CatalogTourListSort sort, bool descending, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        TourPageRequests.Add((page, sort, descending));
        if (ThrowOnGetTours)
        {
            return Task.FromResult(TransportFailure<CatalogTourPageDto>());
        }

        var window = SharedKernel.BuildingBlocks.PageWindow.Create(page, CatalogTourPageDto.ItemsPerPage, Tours.Length);
        var items = Tours.Skip(window.Skip).Take(window.Take).Select(tour => new CatalogTourListItemDto(
            tour.Id, tour.Identifier, tour.Title, tour.Slug, tour.IsPublished, tour.UpdatedAt)).ToArray();
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogTourPageDto(items, window.Total)));
    }

    /// <summary>Returns the tour with the given id, not found if absent, or a transport failure when configured.</summary>
    public async Task<HttpOutcome<CatalogTourDto>> GetTour(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await TourReadGate.WaitAsync(ct);

        if (ThrowOnGetTours)
        {
            return TransportFailure<CatalogTourDto>();
        }

        var tour = Tours.SingleOrDefault(tour => tour.Id == id);
        if (tour is null)
        {
            return HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
        }

        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour);
    }

    /// <summary>Records the request, applies the configured failure or updates the stored tour's presentation fields and version.</summary>
    public async Task<HttpOutcome<CatalogTourDto>> UpdatePresentation(Guid id, UpsertCatalogTourPresentationRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await PresentationSaveGate.WaitAsync(ct);

        if (ValidationException is not null)
        {
            return ValidationFailure<CatalogTourDto>(ValidationException);
        }

        LastPresentationRequest = request;
        if (FailTransportOnUpdate)
        {
            return TransportFailure<CatalogTourDto>();
        }

        if (ThrowAcceptedOnUpdate)
        {
            return HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.Accepted);
        }

        if (UpdateConflictCode is { } conflictCode)
        {
            return HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict) with
            {
                ProblemCode = conflictCode
            };
        }

        var tour = Tours.SingleOrDefault(tour => tour.Id == id);
        if (tour is null)
        {
            return HttpOutcomeMapper.Status<CatalogTourDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
        }

        var updated = tour with
        {
            Title = request.Title,
            Slug = request.Slug,
            Summary = request.Summary,
            Description = request.Description,
            Itinerary = request.Itinerary,
            SeoTitle = request.SeoTitle,
            SeoDescription = request.SeoDescription,
            Version = tour.Version + 1
        };

        Tours = [.. Tours.Select(current => current.Id == id ? updated : current)];
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, updated);
    }

    /// <summary>Marks the tour published, recording the request.</summary>
    public async Task<HttpOutcome> Publish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct)
    {
        return await ChangePublication(id, request, isPublished: true, ct);
    }

    /// <summary>Marks the tour unpublished, recording the request.</summary>
    public async Task<HttpOutcome> Unpublish(Guid id, CatalogTourPublicationRequest request, CancellationToken ct)
    {
        return await ChangePublication(id, request, isPublished: false, ct);
    }

    /// <summary>Returns the configured accessibility draft task or image, or not found when none is set.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> GenerateMediaImageAccessibilityDraft(Guid id, PublicMediaImageAccessibilityDraftRequest request, string entityTag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SentImageEntityTags.Add(entityTag);

        if (ImageChangedMeanwhile)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict));
        }

        if (EntityTagOf(id) != entityTag)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.PreconditionFailed, HttpStatusCode.PreconditionFailed));
        }

        return AccessibilityDraftTask ?? Task.FromResult(Draft is null
            ? HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : StoreImage(Draft));
    }

    /// <summary>Entity tags sent by every draft and every review, in call order.</summary>
    public List<string> SentImageEntityTags { get; } = [];

    /// <summary>When true, the next review stores its text and returns a transport failure.</summary>
    public bool LoseNextReviewReply
    {
        get; set;
    }

    /// <summary>Gets the number of reads of one image.</summary>
    public int GetMediaImageCallCount
    {
        get; private set;
    }

    /// <summary>Returns the configured image with the entity tag of its version, or not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> GetMediaImage(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        GetMediaImageCallCount++;
        return Task.FromResult(Images.FirstOrDefault(image => image.Id == id) is { } stored
            ? Succeeded(stored)
            : HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
    }

    /// <summary>Stores an image with a new version, as a review, a draft or another change of it does.</summary>
    /// <param name="image">The image to store.</param>
    /// <returns>The outcome with the new entity tag.</returns>
    public HttpOutcome<CatalogMediaImageDto> StoreImage(CatalogMediaImageDto image)
    {
        ArgumentNullException.ThrowIfNull(image);

        imageVersions[image.Id] = imageVersions.GetValueOrDefault(image.Id, 1) + 1;
        Images = [.. Images.Select(stored => stored.Id == image.Id ? image : stored)];
        return Succeeded(image);
    }

    private readonly Dictionary<Guid, int> imageVersions = [];

    private string EntityTagOf(Guid imageId) => $"\"{imageVersions.GetValueOrDefault(imageId, 1)}\"";

    private HttpOutcome<CatalogMediaImageDto> Succeeded(CatalogMediaImageDto image) => HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, image) with
    {
        ETag = EntityTagOf(image.Id)
    };

    private static CatalogMediaImageDto Approve(CatalogMediaImageDto image, PublicMediaImageAccessibilityReviewRequest review) =>
        review.Language == PublicContentLanguageTags.EnglishUnitedStates && image.AccessibilityTexts.Count == 0
            ? image with
            {
                AltText = review.AltText ?? string.Empty,
                Caption = review.Caption,
                IsDecorative = review.IsDecorative,
                RequiresHumanReview = false,
                IsAiGenerated = false
            }
            : image with
            {
                AccessibilityTexts =
                [
                    .. image.AccessibilityTexts.Where(text => text.Language != review.Language),
                    new PublicMediaAccessibilityTextDto
                    {
                        Language = review.Language,
                        AltText = review.AltText,
                        Caption = review.Caption,
                        IsDecorative = review.IsDecorative
                    }
                ]
            };

    /// <summary>Whether a save of an image loses to a simultaneous change of the image or its tour.</summary>
    public bool ImageChangedMeanwhile
    {
        get; set;
    }

    /// <summary>When set, the API already has this image, so an upload answers as a repeated create.</summary>
    public CatalogMediaImageDto? StoredImage
    {
        get; set;
    }

    /// <summary>Records the upload, runs the configured handler, reports full progress and returns the uploaded image or not found.</summary>
    public async Task<HttpOutcome<CatalogMediaImageDto>> UploadTourImage(Guid id, CatalogTourImageUploadRequest request, IProgress<long>? progress, CancellationToken ct)
    {
        LastUploadCancellationToken = ct;
        UploadTourImageCallCount++;
        ct.ThrowIfCancellationRequested();

        if (UploadValidationErrors is not null)
        {
            return new HttpOutcome<CatalogMediaImageDto>
            {
                Kind = HttpOutcomeKind.ValidationProblem,
                StatusCode = HttpStatusCode.BadRequest,
                ValidationErrors = UploadValidationErrors
            };
        }

        LastUploadedTourId = id;
        LastUploadedFileName = request.FileName;
        LastUploadedContentType = request.ContentType;
        LastUploadedAltText = request.AltText;
        LastUploadedCaption = request.Caption;
        var uploaded = UploadTourImageHandler is null
            ? UploadedImage
            : await UploadTourImageHandler(id, request, progress, ct);
        progress?.Report(request.ContentLength);
        if (ImageChangedMeanwhile)
        {
            return HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
        }

        if (StoredImage is { } stored)
        {
            return new HttpOutcome<CatalogMediaImageDto>
            {
                Kind = HttpOutcomeKind.Conflict,
                StatusCode = HttpStatusCode.Conflict,
                Location = new Uri($"/api/v1/catalog/media/images/{stored.Id}", UriKind.Relative),
                Value = stored
            };
        }

        return uploaded is null
            ? HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.Created, uploaded);
    }

    /// <summary>Returns all configured images.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto[]>> GetTourImages(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Interlocked.Increment(ref getTourImagesRequests);
        return Task.FromResult(FailImagesWith is { } failure
            ? HttpOutcomeMapper.Status<CatalogMediaImageDto[]>(failure, HttpStatusCode.ServiceUnavailable)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, Images.ToArray()));
    }

    /// <summary>When set, the image list returns this failure instead of <see cref="Images"/>.</summary>
    public HttpOutcomeKind? FailImagesWith
    {
        get; set;
    }

    /// <summary>Returns the next pending image or a configured outcome.</summary>
    public Task<HttpOutcome<CatalogPendingImageReviewDto>> GetNextPendingReviewImage(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var calls = Interlocked.Increment(ref getNextPendingReviewRequests);
        if (ThrowOnGetNextPendingReview)
        {
            return Task.FromResult(TransportFailure<CatalogPendingImageReviewDto>());
        }

        if (NextPendingReviewOutcome is not null)
        {
            return Task.FromResult(NextPendingReviewOutcome);
        }

        if (ThrowOnSubsequentGetNextPendingReview && calls > 1)
        {
            return Task.FromResult(TransportFailure<CatalogPendingImageReviewDto>());
        }

        var image = Images.FirstOrDefault(image => image.RequiresHumanReview ||
            image.AccessibilityTexts.Any(text => text.RequiresHumanReview));
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogPendingImageReviewDto(image)));
    }

    /// <summary>Records the review request and returns the reviewed image, replacing it in <see cref="Images"/>, or not found.</summary>
    public Task<HttpOutcome<CatalogMediaImageDto>> ReviewMediaImageAccessibility(Guid id, PublicMediaImageAccessibilityReviewRequest request, string entityTag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SentImageEntityTags.Add(entityTag);

        if (ValidationException is not null)
        {
            return Task.FromResult(ValidationFailure<CatalogMediaImageDto>(ValidationException));
        }

        LastAccessibilityReviewRequest = request;
        if (ImageChangedMeanwhile)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict));
        }

        if (ReturnNullOnAccessibilityReview)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
        }

        if (Images.FirstOrDefault(image => image.Id == id) is not { } stored)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
        }

        if (EntityTagOf(id) != entityTag)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.PreconditionFailed, HttpStatusCode.PreconditionFailed));
        }

        var reviewed = StoreImage(AccessibilityReviewResult ?? Approve(stored, request));
        if (LoseNextReviewReply)
        {
            LoseNextReviewReply = false;
            return Task.FromResult(TransportFailure<CatalogMediaImageDto>());
        }

        return Task.FromResult(reviewed);
    }

    /// <summary>Records the preview parameters, throws when configured, otherwise returns <see cref="Media"/>.</summary>
    public Task<PublicMediaObjectResponse?> GetMediaPreview(Guid id, int width, string format, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        LastMediaId = id;
        LastMediaWidth = width;
        LastMediaFormat = format;

        if (ThrowOnMediaPreview)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }

        if (MediaPreviewFailure is { } failure)
        {
            throw failure;
        }

        return Task.FromResult(Media);
    }

    private Task<HttpOutcome> ChangePublication(
        Guid id,
        CatalogTourPublicationRequest request,
        bool isPublished,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        LastPublicationRequest = request;
        LastPublicationState = isPublished;

        if (PublicationValidationException is not null)
        {
            return Task.FromResult(new HttpOutcome
            {
                Kind = HttpOutcomeKind.ValidationProblem,
                StatusCode = HttpStatusCode.BadRequest,
                ValidationErrors = PublicationValidationException.ValidationErrors
            });
        }

        if (FailTransportOnPublication)
        {
            return Task.FromResult(new HttpOutcome
            {
                Kind = HttpOutcomeKind.TransportFailure,
                Message = "HTTP transport failed."
            });
        }

        if (ThrowAcceptedOnPublication)
        {
            return Task.FromResult(HttpOutcomeMapper.Status(HttpOutcomeKind.UnexpectedStatus, HttpStatusCode.Accepted));
        }

        var tour = Tours.SingleOrDefault(tour => tour.Id == id);
        if (tour is not null)
        {
            var updated = tour with
            {
                IsPublished = isPublished,
                Version = tour.Version + 1
            };
            Tours = [.. Tours.Select(current => current.Id == id ? updated : current)];
        }

        return Task.FromResult(tour is null
            ? HttpOutcomeMapper.Status(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.NoContent, location: null));
    }

    private static HttpOutcome<TValue> TransportFailure<TValue>() => new()
    {
        Kind = HttpOutcomeKind.TransportFailure,
        Message = "HTTP transport failed."
    };

    private static HttpOutcome<TValue> ValidationFailure<TValue>(ContractValidationException exception) => new()
    {
        Kind = HttpOutcomeKind.ValidationProblem,
        StatusCode = HttpStatusCode.BadRequest,
        ValidationErrors = exception.ValidationErrors
    };
}
