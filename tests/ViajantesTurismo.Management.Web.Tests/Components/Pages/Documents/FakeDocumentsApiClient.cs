using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Documents;

/// <summary>In-memory documents API client that records calls and returns configured documents.</summary>
internal sealed class FakeDocumentsApiClient : IDocumentsApiClient
{
    private readonly Dictionary<Guid, GetDocumentDto> _documents = [];

    /// <summary>When set, a generate call throws it.</summary>
    public Exception? GenerateContractDraftException
    {
        get; set;
    }

    /// <summary>Document summaries returned for each booking.</summary>
    public Dictionary<Guid, IReadOnlyList<GetDocumentSummaryDto>> BookingDocuments { get; } = [];

    /// <summary>When set, listing the documents of a booking returns this failure kind.</summary>
    public HttpOutcomeKind? ListForBookingFailure
    {
        get; set;
    }

    /// <summary>Ids received by calls that list the documents of a booking.</summary>
    public List<Guid> ListedBookingIds { get; } = [];

    /// <inheritdoc />
    public Task<HttpOutcome<IReadOnlyList<GetDocumentSummaryDto>>> ListForBooking(Guid bookingId, CancellationToken ct)
    {
        ListedBookingIds.Add(bookingId);
        return Task.FromResult(ListForBookingFailure is { } failure
            ? new HttpOutcome<IReadOnlyList<GetDocumentSummaryDto>> { Kind = failure }
            : new HttpOutcome<IReadOnlyList<GetDocumentSummaryDto>>
            {
                Kind = HttpOutcomeKind.Succeeded,
                Value = BookingDocuments.GetValueOrDefault(bookingId, [])
            });
    }

    /// <summary>Document returned by a generate call.</summary>
    public GetDocumentDto? GeneratedDocument
    {
        get; set;
    }

    /// <summary>When set, a get call returns a transport failure.</summary>
    public Exception? GetDocumentException
    {
        get; set;
    }

    /// <summary>Overrides the response for a document lookup, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentDto>>>? GetDocumentHandler
    {
        get; set;
    }

    /// <summary>Document returned by a regenerate call when no outcome is configured.</summary>
    public GetDocumentDto? RegeneratedDocument
    {
        get; set;
    }

    /// <summary>Overrides a regenerate response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentDto>>>? RegenerateHandler
    {
        get; set;
    }

    /// <summary>Outcome returned by a regenerate call, overriding the document.</summary>
    public HttpOutcome<GetDocumentDto>? RegenerationOutcome
    {
        get; set;
    }

    /// <summary>Idempotency keys received by generate calls.</summary>
    public List<string> GenerationKeys { get; } = [];

    /// <summary>Idempotency keys received by regenerate calls.</summary>
    public List<string> RegenerationKeys { get; } = [];

    /// <summary>Document returned by a field update instead of the stored one.</summary>
    public GetDocumentDto? UpdatedDocument
    {
        get; set;
    }

    /// <summary>Ids received by acknowledge-changes calls.</summary>
    public List<Guid> AcknowledgedDocumentIds { get; } = [];

    /// <summary>Document returned by an acknowledge-changes call instead of the stored one.</summary>
    public GetDocumentDto? AcknowledgedDocument
    {
        get; set;
    }

    /// <summary>Overrides an acknowledgement response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentDto>>>? AcknowledgeHandler
    {
        get; set;
    }

    /// <summary>When set, an acknowledge-changes call returns this failure kind.</summary>
    public HttpOutcomeKind? AcknowledgeFailure
    {
        get; set;
    }

    /// <summary>Id passed to the last begin-review call.</summary>
    public Guid? LastBeginReviewDocumentId
    {
        get; private set;
    }

    /// <summary>Id passed to the last field update.</summary>
    public Guid? LastUpdatedDocumentId
    {
        get; private set;
    }

    /// <summary>Field id passed to the last field update.</summary>
    public string? LastUpdatedFieldId
    {
        get; private set;
    }

    /// <summary>Value passed to the last field update.</summary>
    public string? LastUpdatedFieldValue
    {
        get; private set;
    }

    /// <summary>Artifact returned by download when no handler is set.</summary>
    public DocumentArtifactResponse? Artifact
    {
        get; set;
    }

    /// <summary>Optional handler that replaces the default artifact download.</summary>
    public Func<Guid, CancellationToken, Task<DocumentArtifactResponse?>>? DownloadArtifactHandler
    {
        get; set;
    }

    /// <summary>Holds returned by a list-holds call.</summary>
    public List<GetDocumentHoldDto> Holds { get; } = [];

    /// <summary>When set, a hold placement returns this failure kind instead of creating a hold.</summary>
    public HttpOutcomeKind? PlaceHoldFailure
    {
        get; set;
    }

    /// <summary>Overrides a hold placement response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentHoldDto>>>? PlaceHoldHandler
    {
        get; set;
    }

    /// <summary>When set, a hold release returns this failure kind instead of releasing.</summary>
    public HttpOutcomeKind? ReleaseHoldFailure
    {
        get; set;
    }

    /// <summary>Overrides a hold release response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentHoldDto>>>? ReleaseHoldHandler
    {
        get; set;
    }

    /// <summary>When set, a release call leaves the hold pending approval, as with two or more active staff members.</summary>
    public bool ReleaseRequiresApproval
    {
        get; set;
    }

    /// <summary>When set, an approve-release call returns this failure kind.</summary>
    public HttpOutcomeKind? ApproveReleaseFailure
    {
        get; set;
    }

    /// <summary>Overrides an approve-release response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentHoldDto>>>? ApproveReleaseHandler
    {
        get; set;
    }

    /// <summary>Holds whose pending release was approved, in call order.</summary>
    public List<Guid> ApprovedReleases { get; } = [];

    /// <summary>When set, a withdraw-release call returns this failure kind.</summary>
    public HttpOutcomeKind? WithdrawReleaseFailure
    {
        get; set;
    }

    /// <summary>Overrides a withdraw-release response, including its completion time.</summary>
    public Func<Guid, Task<HttpOutcome<GetDocumentHoldDto>>>? WithdrawReleaseHandler
    {
        get; set;
    }

    /// <summary>Holds whose pending release was withdrawn, in call order.</summary>
    public List<Guid> WithdrawnReleases { get; } = [];

    /// <summary>When set, a list-holds call returns this failure kind.</summary>
    public HttpOutcomeKind? ListHoldsFailure
    {
        get; set;
    }

    /// <summary>Requests received by place-hold calls.</summary>
    public List<(Guid DocumentId, CreateDocumentHoldDto Dto)> PlacedHolds { get; } = [];

    /// <summary>Requests received by release-hold calls.</summary>
    public List<(Guid DocumentId, Guid HoldId, ReleaseDocumentHoldDto Dto)> ReleasedHolds { get; } = [];

    /// <summary>Queries received by overview calls.</summary>
    public List<DocumentHoldOverviewQuery> OverviewQueries { get; } = [];

    /// <summary>Handler that answers overview calls; the default returns an empty page.</summary>
    public Func<DocumentHoldOverviewQuery, GetDocumentHoldOverviewPageDto>? OverviewHandler
    {
        get; set;
    }

    /// <summary>Overrides a hold overview response, including its completion time.</summary>
    public Func<DocumentHoldOverviewQuery, Task<HttpOutcome<GetDocumentHoldOverviewPageDto>>>? AsyncOverviewHandler
    {
        get; set;
    }

    /// <summary>When set, an overview call returns this failure kind.</summary>
    public HttpOutcomeKind? OverviewFailure
    {
        get; set;
    }

    /// <summary>Stores a document, keyed by its id, for later lookups.</summary>
    public void AddDocument(GetDocumentDto document) => _documents.Add(document.Id, document);

    /// <summary>Gets the number of document lookups attempted.</summary>
    public int DocumentLookupCount
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> GetDocumentById(Guid id, CancellationToken ct)
    {
        DocumentLookupCount++;
        if (GetDocumentHandler is { } handler)
        {
            return await handler(id);
        }

        return GetDocumentException is null
            ? DocumentOutcome(_documents.GetValueOrDefault(id))
            : TransportFailure();
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> GenerateContractDraft(Guid bookingId, string idempotencyKey, CancellationToken ct)
    {
        GenerationKeys.Add(idempotencyKey);
        if (GenerateContractDraftException is not null)
        {
            throw GenerateContractDraftException;
        }

        return Task.FromResult(DocumentOutcome(GeneratedDocument, HttpStatusCode.Created));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> BeginReview(Guid documentId, CancellationToken ct)
    {
        LastBeginReviewDocumentId = documentId;
        return Task.FromResult(DocumentOutcome(GetRequiredDocument(documentId)));
    }

    /// <summary>Gets the review decisions sent for a document, in order: request changes, approve, finalize or void.</summary>
    public List<(string Decision, Guid DocumentId)> ReviewDecisions { get; } = [];

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> RequestChanges(Guid documentId, CancellationToken ct) =>
        Task.FromResult(Decide(nameof(RequestChanges), documentId));

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> AcknowledgeChanges(Guid documentId, CancellationToken ct)
    {
        AcknowledgedDocumentIds.Add(documentId);
        if (AcknowledgeHandler is { } handler)
        {
            return await handler(documentId);
        }

        return AcknowledgeFailure is { } failure
            ? Failed<GetDocumentDto>(failure)
            : DocumentOutcome(AcknowledgedDocument ?? GetRequiredDocument(documentId));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> UpdateField(Guid documentId, string fieldId, UpdateDocumentFieldDto dto, CancellationToken ct)
    {
        LastUpdatedDocumentId = documentId;
        LastUpdatedFieldId = fieldId;
        LastUpdatedFieldValue = dto.Value;
        return Task.FromResult(DocumentOutcome(UpdatedDocument ?? GetRequiredDocument(documentId)));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> Approve(Guid documentId, CancellationToken ct) =>
        Task.FromResult(Decide(nameof(Approve), documentId));

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> Finalize(Guid documentId, CancellationToken ct) =>
        Task.FromResult(Decide(nameof(Finalize), documentId));

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDto>> Regenerate(Guid documentId, string idempotencyKey, CancellationToken ct)
    {
        RegenerationKeys.Add(idempotencyKey);
        if (RegenerateHandler is { } handler)
        {
            return await handler(documentId);
        }

        return RegenerationOutcome ?? DocumentOutcome(RegeneratedDocument ?? GetRequiredDocument(documentId));
    }

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDto>> Void(Guid documentId, CancellationToken ct) =>
        Task.FromResult(Decide(nameof(Void), documentId));

    private HttpOutcome<GetDocumentDto> Decide(string decision, Guid documentId)
    {
        ReviewDecisions.Add((decision, documentId));
        return DocumentOutcome(DecidedDocument ?? GetRequiredDocument(documentId));
    }

    /// <summary>Gets or sets the document returned after a review decision; the stored document when unset.</summary>
    public GetDocumentDto? DecidedDocument
    {
        get; set;
    }

    /// <inheritdoc />
    public async Task<DocumentArtifactResponse?> DownloadFinalizedArtifact(Guid documentId, CancellationToken ct) =>
        DownloadArtifactHandler is null
            ? Artifact
            : await DownloadArtifactHandler(documentId, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> PlaceHold(Guid documentId, CreateDocumentHoldDto dto, CancellationToken ct)
    {
        PlacedHolds.Add((documentId, dto));
        if (PlaceHoldHandler is { } handler)
        {
            return await handler(documentId);
        }

        if (PlaceHoldFailure is { } failure)
        {
            return Failed<GetDocumentHoldDto>(failure);
        }

        var hold = DocumentHoldTestData.Create(basis: dto.Basis, purposeCode: dto.PurposeCode, authorityReference: dto.AuthorityReference, reviewDueAt: dto.ReviewDueAt) with
        {
            Id = dto.Id,
            ExpiresAt = dto.ExpiresAt
        };
        Holds.Add(hold);
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.Created, hold);
    }

    /// <inheritdoc />
    public Task<HttpOutcome<IReadOnlyList<GetDocumentHoldDto>>> ListHolds(Guid documentId, CancellationToken ct) =>
        Task.FromResult(ListHoldsFailure is { } failure
            ? Failed<IReadOnlyList<GetDocumentHoldDto>>(failure)
            : HttpOutcomeMapper.Succeeded<IReadOnlyList<GetDocumentHoldDto>>(HttpStatusCode.OK, [.. Holds]));

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> ReleaseHold(Guid documentId, Guid holdId, ReleaseDocumentHoldDto dto, CancellationToken ct)
    {
        ReleasedHolds.Add((documentId, holdId, dto));
        if (ReleaseHoldHandler is { } handler)
        {
            return await handler(documentId);
        }

        if (ReleaseHoldFailure is { } failure)
        {
            return Failed<GetDocumentHoldDto>(failure);
        }

        if (ReleaseRequiresApproval)
        {
            var pendingIndex = Holds.FindIndex(hold => hold.Id == holdId);
            var pending = Holds[pendingIndex] with
            {
                PendingRelease = new GetDocumentHoldReleaseRequestDto
                {
                    ProposedBy = "actor-release",
                    ProposedAt = TimeProvider.System.GetUtcNow(),
                    ReasonCode = dto.ReasonCode,
                    ActiveStaffCount = 2,
                },
            };
            Holds[pendingIndex] = pending;
            return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, pending);
        }

        var index = Holds.FindIndex(hold => hold.Id == holdId);
        var released = Holds[index] with
        {
            IsRestraining = false,
            ReleasedBy = "actor-release",
            ReleasedAt = TimeProvider.System.GetUtcNow(),
            ReleaseReasonCode = dto.ReasonCode
        };
        Holds[index] = released;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, released);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> ApproveHoldRelease(Guid documentId, Guid holdId, CancellationToken ct)
    {
        ApprovedReleases.Add(holdId);
        if (ApproveReleaseHandler is { } handler)
        {
            return await handler(documentId);
        }

        if (ApproveReleaseFailure is { } failure)
        {
            return Failed<GetDocumentHoldDto>(failure);
        }

        var index = Holds.FindIndex(hold => hold.Id == holdId);
        var released = Holds[index] with
        {
            IsRestraining = false,
            ReleasedBy = "actor-approver",
            ReleasedAt = TimeProvider.System.GetUtcNow(),
            ReleaseReasonCode = Holds[index].PendingRelease?.ReasonCode,
            PendingRelease = null,
        };
        Holds[index] = released;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, released);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldDto>> WithdrawHoldRelease(Guid documentId, Guid holdId, CancellationToken ct)
    {
        WithdrawnReleases.Add(holdId);
        if (WithdrawReleaseHandler is { } handler)
        {
            return await handler(documentId);
        }

        if (WithdrawReleaseFailure is { } failure)
        {
            return Failed<GetDocumentHoldDto>(failure);
        }

        var index = Holds.FindIndex(hold => hold.Id == holdId);
        var kept = Holds[index] with
        {
            PendingRelease = null,
        };
        Holds[index] = kept;
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, kept);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentHoldOverviewPageDto>> ListHoldOverview(DocumentHoldOverviewQuery query, CancellationToken ct)
    {
        OverviewQueries.Add(query);
        if (AsyncOverviewHandler is { } handler)
        {
            return await handler(query);
        }

        if ((query.DocumentId is null ? OverviewFailure : ListHoldsFailure) is { } failure)
        {
            return Failed<GetDocumentHoldOverviewPageDto>(failure);
        }

        var page = OverviewHandler?.Invoke(query)
            ?? (query.DocumentId is { } documentId
                ? ScopedHoldPage(query, documentId)
                : new GetDocumentHoldOverviewPageDto { Items = [], Page = query.Page, PageSize = query.PageSize, HasMore = false });
        return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, page);
    }

    /// <summary>Releases a delayed documents response after the intervening steps finish.</summary>
    public static async Task ReleaseAfter(Func<Task> whilePending, Action release)
    {
        try
        {
            await whilePending();
        }
        finally
        {
            release();
        }
    }

    private GetDocumentHoldOverviewPageDto ScopedHoldPage(DocumentHoldOverviewQuery query, Guid documentId) => new()
    {
        Items = [.. Holds.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(hold =>
            new GetDocumentHoldOverviewItemDto { DocumentId = documentId, LineageId = documentId, Hold = hold })],
        Page = query.Page,
        PageSize = query.PageSize,
        HasMore = Holds.Count > query.Page * query.PageSize,
        IsLineageRestrained = Holds.Any(hold => hold.IsRestraining)
    };

    private static HttpOutcome<T> Failed<T>(HttpOutcomeKind kind) where T : class =>
        HttpOutcomeMapper.Status<T>(kind, kind == HttpOutcomeKind.Forbidden ? HttpStatusCode.Forbidden : HttpStatusCode.BadRequest);

    private GetDocumentDto GetRequiredDocument(Guid id) =>
        _documents.GetValueOrDefault(id) ?? throw new InvalidOperationException("The configured document was not found.");

    private static HttpOutcome<GetDocumentDto> DocumentOutcome(
        GetDocumentDto? document,
        HttpStatusCode successStatusCode = HttpStatusCode.OK) =>
        document is null
            ? HttpOutcomeMapper.Status<GetDocumentDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound)
            : HttpOutcomeMapper.Succeeded(successStatusCode, document);

    private static HttpOutcome<GetDocumentDto> TransportFailure() => new()
    {
        Kind = HttpOutcomeKind.TransportFailure,
        Message = "HTTP transport failed."
    };
}
