using System.Net;
using SharedKernel.BuildingBlocks;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>In-memory public content API client that guards stored entries with their version and records the last saved key and request.</summary>
internal sealed class FakePublicContentApiClient : IPublicContentApiClient
{
    private readonly List<string?> pageRequests = [];
    private readonly Dictionary<Guid, int> versions = [];

    /// <summary>Gets the requested overview pages in call order.</summary>
    public IReadOnlyList<string?> PageRequests => pageRequests;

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

    /// <summary>Identifiers sent by every save, in call order.</summary>
    public List<Guid> SentIds { get; } = [];

    /// <summary>Entity tags sent by every save, in call order.</summary>
    public List<string?> SentEntityTags { get; } = [];

    /// <summary>When true, the next save stores its values and returns a transport failure.</summary>
    public bool LoseNextReply
    {
        get; set;
    }

    /// <summary>When set, a save answers with this conflict.</summary>
    public HttpOutcome<PublicContentDto>? SaveConflict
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

        return Task.FromResult(Find(key) is { } content
            ? Succeeded(content)
            : HttpOutcomeMapper.Status<PublicContentDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));
    }

    /// <summary>Changes a stored entry as another editor does.</summary>
    /// <param name="key">The key of the entry.</param>
    /// <param name="title">The new title in every language, or null to raise only the version.</param>
    public void ChangeStored(string key, string? title)
    {
        var stored = Find(key) ?? throw new InvalidOperationException("The entry is not stored.");
        var changed = CreateEntry(stored.Key, stored.Id, stored.SourceLanguage, stored.Variants.Select(variant => new PublicContentVariantDto
        {
            Language = variant.Language,
            Title = title ?? variant.Title,
            Body = variant.Body,
            RequiresHumanReview = variant.RequiresHumanReview
        }));
        Store(changed);
    }

    private PublicContentDto? Find(string key) =>
        Content.FirstOrDefault(entry => string.Equals(entry.Key.Trim(), key.Trim(), StringComparison.OrdinalIgnoreCase));

    private void Store(PublicContentDto entry)
    {
        versions[entry.Id] = Find(entry.Key) is null ? 1 : versions.GetValueOrDefault(entry.Id, 1) + 1;
        Content = [.. Content.Where(stored => stored.Id != entry.Id), entry];
    }

    private string EntityTagOf(PublicContentDto entry) => $"\"{versions.GetValueOrDefault(entry.Id, 1)}\"";

    private HttpOutcome<PublicContentDto> Succeeded(PublicContentDto entry) => HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, entry) with
    {
        ETag = EntityTagOf(entry)
    };

    /// <inheritdoc />
    public async Task<HttpOutcome<PublicContentDto>> SaveContent(string key, UpsertPublicContentRequest request, string? entityTag, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await SaveGate.WaitAsync(ct);
        return Save(key, request, entityTag);
    }

    private HttpOutcome<PublicContentDto> Save(string key, UpsertPublicContentRequest request, string? entityTag)
    {
        SentIds.Add(request.Id);
        SentEntityTags.Add(entityTag);
        if (SaveConflict is { } conflict)
        {
            return conflict;
        }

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

        var stored = Find(key);
        if (stored is not null && stored.Id != request.Id)
        {
            return HttpOutcomeMapper.Status<PublicContentDto>(HttpOutcomeKind.Conflict, HttpStatusCode.Conflict);
        }

        if (stored is not null && entityTag is null)
        {
            return HttpOutcomeMapper.Status<PublicContentDto>(HttpOutcomeKind.Conflict, HttpStatusCode.PreconditionRequired) with
            {
                Location = new Uri($"/api/v1/catalog/public-content/{key}", UriKind.Relative)
            };
        }

        if (entityTag is not null && (stored is null || EntityTagOf(stored) != entityTag))
        {
            return HttpOutcomeMapper.Status<PublicContentDto>(HttpOutcomeKind.PreconditionFailed, HttpStatusCode.PreconditionFailed);
        }

        SavedKey = key;
        SavedRequest = request;

        var saved = CreateEntry(key, request.Id, request.SourceLanguage, request.Variants);
        Store(saved);
        if (LoseNextReply)
        {
            LoseNextReply = false;
            return new HttpOutcome<PublicContentDto>
            {
                Kind = HttpOutcomeKind.TransportFailure,
                Message = "HTTP transport failed."
            };
        }

        return Succeeded(saved);
    }

    private static PublicContentDto CreateEntry(string key, Guid id, string sourceLanguage, IEnumerable<PublicContentVariantDto> variants)
    {
        PublicContentVariantDto[] entryVariants = [.. variants];
        return new PublicContentDto
        {
            Id = id,
            Key = key,
            SourceLanguage = sourceLanguage,
            PublicationState = entryVariants.Any(variant => variant.RequiresHumanReview) ? "ReviewRequired" : "Draft",
            Variants = [.. entryVariants]
        };
    }
}
