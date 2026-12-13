using SharedKernel.BuildingBlocks;
using System.Collections.Concurrent;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Public.Web.Tests.Infrastructure;

/// <summary>In-memory <see cref="IPublicCatalogApiClient"/> fake with failure, cancellation and request controls.</summary>
internal sealed class FakePublicCatalogApiClient : IPublicCatalogApiClient
{
    private readonly List<TourSummaryDto> tours = [];
    private readonly List<TourDetailsDto> tourDetails = [];
    private readonly List<int> sitemapTourLimits = [];
    private readonly ConcurrentDictionary<string, PublicContentVariantDto> contentByKeyAndCulture = new(StringComparer.OrdinalIgnoreCase);
    private int detailsPageRequestCount;
    private int tourPageRequestCount;

    /// <summary>When true, the tour list returns a transport failure.</summary>
    public bool FailListRequests
    {
        get; set;
    }

    /// <summary>When true, the tour list throws <see cref="OperationCanceledException"/>.</summary>
    public bool ThrowOperationCanceledExceptionOnListRequests
    {
        get; set;
    }

    /// <summary>When true, tour list, sitemap and gallery index requests throw <see cref="HttpRequestException"/>.</summary>
    public bool ThrowHttpRequestExceptionOnListRequests
    {
        get; set;
    }

    /// <summary>When true, tour detail and album requests throw <see cref="HttpRequestException"/>.</summary>
    public bool ThrowHttpRequestExceptionOnDetailsRequests
    {
        get; set;
    }

    /// <summary>When true, content requests throw <see cref="HttpRequestException"/>.</summary>
    public bool ThrowHttpRequestExceptionOnContentRequests
    {
        get; set;
    }

    /// <summary>When true, media requests throw <see cref="OperationCanceledException"/>.</summary>
    public bool ThrowOperationCanceledExceptionOnMediaRequests
    {
        get; set;
    }

    /// <summary>When true, media requests throw <see cref="HttpRequestException"/>.</summary>
    public bool FailMediaRequests
    {
        get; set;
    }

    /// <summary>When true, tour detail requests return a transport failure.</summary>
    public bool FailDetailsRequests
    {
        get; set;
    }

    /// <summary>When true, tour detail requests throw <see cref="OperationCanceledException"/>.</summary>
    public bool ThrowOperationCanceledExceptionOnDetailsRequests
    {
        get; set;
    }

    /// <summary>When true, content requests return a transport failure.</summary>
    public bool FailContentRequests
    {
        get; set;
    }

    /// <summary>When true, content requests throw <see cref="OperationCanceledException"/>.</summary>
    public bool ThrowOperationCanceledExceptionOnContentRequests
    {
        get; set;
    }

    /// <summary>Optional task that holds tour list and content responses until the test releases them.</summary>
    public Task? ListAndContentResponseGate
    {
        get; set;
    }

    /// <summary>Completed when a tour list request starts, if set.</summary>
    public TaskCompletionSource? ListStarted
    {
        get; set;
    }

    /// <summary>Completed when a content request starts, if set.</summary>
    public TaskCompletionSource? ContentStarted
    {
        get; set;
    }

    /// <summary>Gets the number of tour photo page requests.</summary>
    public int DetailsPageRequestCount => Volatile.Read(ref detailsPageRequestCount);

    /// <summary>Completed when a tour photo page request starts, if set.</summary>
    public TaskCompletionSource? DetailsPageStarted
    {
        get; set;
    }

    /// <summary>Response returned by media requests; null simulates a missing object.</summary>
    public PublicMediaObjectResponse? Media
    {
        get; set;
    }

    /// <summary>Id of the latest media request.</summary>
    public Guid? LastMediaId
    {
        get; private set;
    }

    /// <summary>Width of the latest media request.</summary>
    public int? LastMediaWidth
    {
        get; private set;
    }

    /// <summary>Format of the latest media request.</summary>
    public string? LastMediaFormat
    {
        get; private set;
    }

    /// <summary>Gets the number of requests to the published tour browse page.</summary>
    public int TourPageRequestCount => Volatile.Read(ref tourPageRequestCount);

    /// <summary>Limits requested by the sitemap route in request order.</summary>
    public IReadOnlyList<int> SitemapTourLimits => sitemapTourLimits;

    /// <summary>Adds a tour to both the details store and the summary list.</summary>
    public void AddTour(TourDetailsDto tour)
    {
        ArgumentNullException.ThrowIfNull(tour);

        tourDetails.Add(tour);
        tours.Add(new TourSummaryDto
        {
            Title = tour.Title,
            Slug = tour.Slug,
            Summary = tour.Summary,
            Images = tour.Images,
            UpdatedAt = tour.UpdatedAt
        });
    }

    /// <summary>Adds a tour to the summary list only.</summary>
    public void AddTour(TourSummaryDto tour)
    {
        ArgumentNullException.ThrowIfNull(tour);

        tours.Add(tour);
    }

    /// <summary>Adds content for <c>home.hero</c> in the given culture.</summary>
    public void AddContent(string culture, PublicContentVariantDto content)
    {
        AddContent("home.hero", culture, content);
    }

    /// <summary>Adds content for the given key and culture; keys compare case-insensitively.</summary>
    public void AddContent(string key, string culture, PublicContentVariantDto content)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);

        contentByKeyAndCulture[CreateContentKey(key, culture)] = content;
    }

    /// <summary>Waits for the startup signals and releases the responses even when the wait fails.</summary>
    public static async Task ReleaseResponsesAfter(Task requestsStarted, TaskCompletionSource allowResponses, CancellationToken ct)
    {
        try
        {
            await requestsStarted.WaitAsync(ct);
        }
        finally
        {
            allowResponses.TrySetResult();
        }
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublishedTourPageDto>> GetPublishedTourPage(string? page, int pageSize, CancellationToken ct)
    {
        Interlocked.Increment(ref tourPageRequestCount);
        await ObserveTourList(ct);
        if (FailListRequests)
        {
            return TransportFailure<PublishedTourPageDto>();
        }

        var window = PageWindow.Create(page, pageSize, tours.Count);
        if (window.IsOutOfRange)
        {
            return HttpOutcomeMapper.Status<PublishedTourPageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
        }

        var items = tours.OrderBy(tour => tour.Title, StringComparer.Ordinal).ThenBy(tour => tour.Slug, StringComparer.Ordinal)
            .Skip(window.Skip).Take(window.Take)
            .Select(tour => tour with
            {
                Images = [.. tour.Images.OrderByDescending(image => image.IsCover).ThenBy(image => image.SortOrder).ThenBy(image => image.Id).Take(1)]
            })
            .ToArray();
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new PublishedTourPageDto(window.Page, window.PageSize, window.Total, items));
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublishedTourSitemapEntryDto[]>> GetPublishedTourSitemapEntries(int limit, CancellationToken ct)
    {
        sitemapTourLimits.Add(limit);
        await ObserveTourList(ct);
        return FailListRequests
            ? TransportFailure<PublishedTourSitemapEntryDto[]>()
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tours.Take(limit)
                .Select(tour => new PublishedTourSitemapEntryDto(tour.Slug, tour.UpdatedAt))
                .ToArray());
    }

    private async Task ObserveTourList(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ListStarted?.TrySetResult();

        if (ListAndContentResponseGate is { } responseGate)
        {
            await responseGate.WaitAsync(ct);
        }

        if (ThrowOperationCanceledExceptionOnListRequests)
        {
            throw new OperationCanceledException("Catalog request canceled upstream.");
        }

        if (ThrowHttpRequestExceptionOnListRequests)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }
    }

    /// <summary>Returns the tour with the given slug, not found if absent, honoring the failure switches.</summary>
    private Task<HttpOutcome<TourDetailsDto>> ReadPublishedTour(string slug, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (ThrowOperationCanceledExceptionOnDetailsRequests)
        {
            throw new OperationCanceledException("Catalog details request canceled upstream.");
        }

        if (ThrowHttpRequestExceptionOnDetailsRequests)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }

        if (FailDetailsRequests)
        {
            return Task.FromResult(TransportFailure<TourDetailsDto>());
        }

        var tour = tourDetails.FirstOrDefault(tour => string.Equals(tour.Slug, slug, StringComparison.Ordinal));
        return Task.FromResult(tour is null
            ? HttpOutcomeMapper.Status<TourDetailsDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour));
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublishedTourDetailsPageDto>> GetPublishedTourDetailsPage(string slug, string? page, CancellationToken ct)
    {
        Interlocked.Increment(ref detailsPageRequestCount);
        DetailsPageStarted?.TrySetResult();
        var details = await ReadPublishedTour(slug, ct);
        if (details.Kind == HttpOutcomeKind.NotFound)
        {
            return HttpOutcomeMapper.Status<PublishedTourDetailsPageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
        }

        if (details.Value is not { } tour)
        {
            return TransportFailure<PublishedTourDetailsPageDto>();
        }

        var images = tour.Images.OrderByDescending(image => image.IsCover).ThenBy(image => image.SortOrder).ThenBy(image => image.Id).ToArray();
        var window = PageWindow.Create(page, PublishedTourDetailsPageDto.PhotosPerPage, Math.Max(0, images.Length - 1));
        if (window.IsOutOfRange)
        {
            return HttpOutcomeMapper.Status<PublishedTourDetailsPageDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound);
        }

        var detail = tour with
        {
            Images = [.. images.Take(1), .. images.Skip(window.Skip + 1).Take(window.Take)]
        };
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new PublishedTourDetailsPageDto(detail, window.Page, window.PageSize, window.Total));
    }

    /// <summary>Returns content for the key and culture (<c>en-US</c> when blank), not found if absent, honoring the failure switches.</summary>
    public async Task<HttpOutcome<PublicContentVariantDto>> GetPublicContent(string key, string? culture, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ContentStarted?.TrySetResult();

        if (ListAndContentResponseGate is { } responseGate)
        {
            await responseGate.WaitAsync(ct);
        }

        if (ThrowOperationCanceledExceptionOnContentRequests)
        {
            throw new OperationCanceledException("Catalog content request canceled upstream.");
        }

        if (ThrowHttpRequestExceptionOnContentRequests)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }

        if (FailContentRequests)
        {
            return TransportFailure<PublicContentVariantDto>();
        }

        var requestedCulture = string.IsNullOrWhiteSpace(culture) ? "en-US" : culture;
        contentByKeyAndCulture.TryGetValue(CreateContentKey(key, requestedCulture), out var content);
        return content is null
            ? HttpOutcomeMapper.Status<PublicContentVariantDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, content);
    }

    /// <summary>The exception every media read throws, if set.</summary>
    public Exception? MediaFailure
    {
        get; set;
    }

    /// <summary>Records the requested id, width and format, then returns <see cref="Media"/> or throws per the failure switches.</summary>
    public Task<PublicMediaObjectResponse?> GetPublicMedia(Guid id, int width, string format, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        LastMediaId = id;
        LastMediaWidth = width;
        LastMediaFormat = format;

        if (MediaFailure is { } failure)
        {
            throw failure;
        }

        if (ThrowOperationCanceledExceptionOnMediaRequests)
        {
            throw new OperationCanceledException("Catalog media request canceled upstream.");
        }

        if (FailMediaRequests)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }

        return Task.FromResult(Media);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogGalleryIndexDto>> ListPublishedAlbums(string culture, string? page, CancellationToken ct)
    {
        await ObserveTourList(ct);
        if (FailListRequests)
        {
            return TransportFailure<CatalogGalleryIndexDto>();
        }

        var albums = tours.Where(tour => tour.Images.Count > 0).Select(tour => new CatalogGallerySummaryDto(
            tour.Slug, tour.Title, "en-US", tour.Images.Count,
            tour.Images.OrderByDescending(image => image.IsCover).ThenBy(image => image.SortOrder).First())).ToArray();
        var window = PageWindow.Create(page, 24, albums.Length);

        return window.IsOutOfRange
            ? HttpOutcomeMapper.Status<CatalogGalleryIndexDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogGalleryIndexDto(
                window.Page, window.PageSize, window.Total, [.. albums.Skip(window.Skip).Take(window.Take)]));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogGalleryAlbumDto>> GetPublishedAlbum(string slug, string culture, string? page, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (ThrowOperationCanceledExceptionOnDetailsRequests)
        {
            throw new OperationCanceledException("Catalog album request canceled upstream.");
        }

        if (ThrowHttpRequestExceptionOnDetailsRequests)
        {
            throw new HttpRequestException("Catalog unavailable.");
        }

        if (FailDetailsRequests)
        {
            return Task.FromResult(TransportFailure<CatalogGalleryAlbumDto>());
        }

        var tour = tours.Find(tour => string.Equals(tour.Slug, slug, StringComparison.Ordinal));
        var window = PageWindow.Create(page, 24, tour?.Images.Count ?? 0);
        if (tour is null || window.Total == 0 || window.IsOutOfRange)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogGalleryAlbumDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
        }

        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, new CatalogGalleryAlbumDto(
            tour.Slug, tour.Title, "en-US", window.Page, window.PageSize, window.Total,
            [.. tour.Images.OrderBy(image => image.SortOrder).Skip(window.Skip).Take(window.Take)])));
    }

    private static string CreateContentKey(string key, string culture) => $"{key}\u001F{culture}";

    private static HttpOutcome<TValue> TransportFailure<TValue>() => new()
    {
        Kind = HttpOutcomeKind.TransportFailure,
        Message = "HTTP transport failed."
    };
}
