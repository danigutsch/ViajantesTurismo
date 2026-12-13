using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Keeps one photo credit per image with its version, and applies the review transitions like the Catalog API.</summary>
internal sealed class FakePhotoCreditsApiClient : ICatalogPhotoCreditsApiClient
{
    private readonly Dictionary<Guid, CatalogPhotoCreditReviewDto> reviews = [];

    /// <summary>Gets the last credit recorded through the client.</summary>
    public CatalogPhotoCreditDto? LastRecordedCredit
    {
        get; private set;
    }

    /// <summary>Gets or sets an outcome kind that every change returns instead of succeeding.</summary>
    public HttpOutcomeKind? FailChangesWith
    {
        get; set;
    }

    /// <summary>Gets or sets an outcome kind that reads return instead of the stored credit.</summary>
    public HttpOutcomeKind? FailReadsWith
    {
        get; set;
    }

    /// <summary>When true, the next change is stored and returns a transport failure.</summary>
    public bool LoseNextReply
    {
        get; set;
    }

    /// <summary>Gets the entity tags that the changes sent, in call order.</summary>
    public List<string?> SentEntityTags { get; } = [];

    /// <summary>Stores a credit as another administrator would.</summary>
    public void Store(Guid imageId, CatalogPhotoCreditStatus status, CatalogPhotoCreditDto credit, string administrator = "other-admin")
    {
        var current = reviews.GetValueOrDefault(imageId);
        var entry = new CatalogPhotoCreditAuditEntryDto(OperationOf(status), administrator, DateTimeOffset.UnixEpoch);
        reviews[imageId] = new CatalogPhotoCreditReviewDto(imageId, status, credit, [.. current?.Audit ?? [], entry]);
    }

    /// <summary>Gets the stored credit of the image.</summary>
    public CatalogPhotoCreditReviewDto StoredCredit(Guid imageId) => reviews[imageId];

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct) =>
        Task.FromResult(FailReadsWith is { } failure
            ? HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(failure, HttpStatusCode.ServiceUnavailable)
            : reviews.TryGetValue(imageId, out var review)
            ? Succeeded(review)
            : HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(
        Guid imageId, CatalogPhotoCreditDto credit, string? entityTag, CancellationToken ct)
    {
        LastRecordedCredit = credit;
        return await Change(imageId, CatalogPhotoCreditStatus.Recorded, credit, entityTag);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditStatus.Approved, null, entityTag);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditStatus.Published, null, entityTag);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, string entityTag, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditStatus.Withdrawn, null, entityTag);

    private Task<HttpOutcome<CatalogPhotoCreditReviewDto>> Change(
        Guid imageId, CatalogPhotoCreditStatus status, CatalogPhotoCreditDto? credit, string? entityTag)
    {
        SentEntityTags.Add(entityTag);
        if (FailChangesWith is { } failure)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(failure, HttpStatusCode.BadRequest));
        }

        var current = reviews.GetValueOrDefault(imageId);
        if (entityTag is null && current is not null)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(HttpOutcomeKind.Conflict, HttpStatusCode.PreconditionRequired) with
            {
                Location = new Uri($"/credits/{imageId}", UriKind.Relative)
            });
        }

        if (current is not null && entityTag != EntityTagOf(current))
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(HttpOutcomeKind.PreconditionFailed, HttpStatusCode.PreconditionFailed));
        }

        var fields = credit ?? current?.Credit ?? throw new InvalidOperationException("A transition requires a recorded credit.");
        Store(imageId, status, fields, "sole-admin");
        if (LoseNextReply)
        {
            LoseNextReply = false;
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(HttpOutcomeKind.TransportFailure, HttpStatusCode.ServiceUnavailable));
        }

        return Task.FromResult(Succeeded(reviews[imageId]));
    }

    private static HttpOutcome<CatalogPhotoCreditReviewDto> Succeeded(CatalogPhotoCreditReviewDto review) =>
        HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, review) with
        {
            ETag = EntityTagOf(review)
        };

    private static string EntityTagOf(CatalogPhotoCreditReviewDto review) => $"\"{review.Audit.Count}\"";

    private static CatalogPhotoCreditOperation OperationOf(CatalogPhotoCreditStatus status) => status switch
    {
        CatalogPhotoCreditStatus.Approved => CatalogPhotoCreditOperation.Approve,
        CatalogPhotoCreditStatus.Published => CatalogPhotoCreditOperation.Publish,
        CatalogPhotoCreditStatus.Withdrawn => CatalogPhotoCreditOperation.Withdraw,
        _ => CatalogPhotoCreditOperation.Record
    };
}
