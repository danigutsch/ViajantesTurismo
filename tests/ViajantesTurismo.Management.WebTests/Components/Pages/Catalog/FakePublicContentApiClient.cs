using System.Net;
using SharedKernel.BuildingBlocks;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Catalog;

/// <summary>In-memory public content API client that records the last saved key and request.</summary>
internal sealed class FakePublicContentApiClient : IPublicContentApiClient
{
    private readonly List<string?> pageRequests = [];

    /// <summary>Gets the requested overview pages in call order.</summary>
    public IReadOnlyList<string?> PageRequests => pageRequests;

    /// <summary>Gets the number of full content collection reads.</summary>
    public int ListCallCount
    {
        get; private set;
    }

    /// <summary>Content entries returned by the fake and replaced by a successful save.</summary>
    public PublicContentDto[] Content { get; set; } = [];

    /// <summary>Gates awaited by successive overview page reads, after each read has taken its snapshot of the content.</summary>
    public Queue<Task> PageGates { get; } = new();

    /// <summary>Gate awaited by a save before it answers.</summary>
    public Task SaveGate { get; set; } = Task.CompletedTask;

    /// <summary>When true, the list call returns a transport failure.</summary>
    public bool ThrowOnGetContent
    {
        get; set;
    }

    /// <summary>When true, a save returns a transport failure.</summary>
    public bool ThrowOnSaveContent
    {
        get; set;
    }

    /// <summary>When set, a save returns a validation-problem outcome carrying its errors.</summary>
    public ContractValidationException? ValidationException
    {
        get; set;
    }

    /// <summary>Key passed to the last successful save, or null if none.</summary>
    public string? SavedKey
    {
        get; private set;
    }

    /// <summary>Request passed to the last successful save, or null if none.</summary>
    public UpsertPublicContentRequest? SavedRequest
    {
        get; private set;
    }

    /// <inheritdoc />
    public Task<HttpOutcome<PublicContentDto[]>> GetContent(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        ListCallCount++;

        return Task.FromResult(ThrowOnGetContent
            ? new HttpOutcome<PublicContentDto[]>
            {
                Kind = HttpOutcomeKind.TransportFailure,
                Message = "HTTP transport failed."
            }
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, Content));
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentOverviewPageDto>> GetContentPage(string? page, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        pageRequests.Add(page);
        var outcome = ReadContentPage(page);
        if (PageGates.TryDequeue(out var gate))
        {
            await gate.WaitAsync(ct);
        }

        return outcome;
    }

    private HttpOutcome<PublicContentOverviewPageDto> ReadContentPage(string? page)
    {
        if (ThrowOnGetContent)
        {
            return new HttpOutcome<PublicContentOverviewPageDto>
            {
                Kind = HttpOutcomeKind.TransportFailure,
                Message = "HTTP transport failed."
            };
        }

        var window = PageWindow.Create(page, PublicContentOverviewPageDto.ItemsPerPage, Content.Length);
        var entries = Content.OrderBy(entry => entry.Key, StringComparer.Ordinal)
            .Skip(window.Skip)
            .Take(window.Take)
            .Select(entry => new PublicContentOverviewItemDto(entry.Key, entry.PublicationState))
            .ToArray();
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK,
            new PublicContentOverviewPageDto(entries, Content.Length));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<PublicContentDto>> GetContent(string key, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var content = Content.FirstOrDefault(entry => string.Equals(entry.Key, key, StringComparison.Ordinal));
        return Task.FromResult(content is null
            ? HttpOutcomeMapper.Status<PublicContentDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, content));
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentDto>> SaveContent(string key, UpsertPublicContentRequest request, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await SaveGate.WaitAsync(ct);
        return Save(key, request);
    }

    private HttpOutcome<PublicContentDto> Save(string key, UpsertPublicContentRequest request)
    {

        if (ThrowOnSaveContent)
        {
            return new HttpOutcome<PublicContentDto>
            {
                Kind = HttpOutcomeKind.TransportFailure,
                Message = "HTTP transport failed."
            };
        }

        if (ValidationException is not null)
        {
            return new HttpOutcome<PublicContentDto>
            {
                Kind = HttpOutcomeKind.ValidationProblem,
                StatusCode = HttpStatusCode.BadRequest,
                ValidationErrors = ValidationException.ValidationErrors
            };
        }

        SavedKey = key;
        SavedRequest = request;

        var saved = new PublicContentDto
        {
            Key = key,
            SourceLanguage = request.SourceLanguage,
            PublicationState = request.Variants.Any(variant => variant.RequiresHumanReview)
                ? "ReviewRequired"
                : "Draft"
        };

        foreach (var variant in request.Variants)
        {
            saved.Variants.Add(variant);
        }

        Content = [saved];

        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, saved);
    }
}
