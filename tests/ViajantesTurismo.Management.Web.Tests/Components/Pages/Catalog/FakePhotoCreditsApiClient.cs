using System.Net;
using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Keeps one photo credit per image and applies the review transitions like the Catalog API.</summary>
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

    /// <inheritdoc />
    public Task<HttpOutcome<CatalogPhotoCreditReviewDto>> GetCredit(Guid imageId, CancellationToken ct) =>
        Task.FromResult(FailReadsWith is { } failure
            ? HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(failure, HttpStatusCode.ServiceUnavailable)
            : reviews.TryGetValue(imageId, out var review)
            ? HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, review)
            : HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound));

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> RecordCredit(Guid imageId, CatalogPhotoCreditDto credit, CancellationToken ct)
    {
        LastRecordedCredit = credit;
        return await Change(imageId, CatalogPhotoCreditOperation.Record, CatalogPhotoCreditStatus.Recorded, credit);
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> ApproveCredit(Guid imageId, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditOperation.Approve, CatalogPhotoCreditStatus.Approved, null);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> PublishCredit(Guid imageId, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditOperation.Publish, CatalogPhotoCreditStatus.Published, null);

    /// <inheritdoc />
    public async Task<HttpOutcome<CatalogPhotoCreditReviewDto>> WithdrawCredit(Guid imageId, CancellationToken ct) =>
        await Change(imageId, CatalogPhotoCreditOperation.Withdraw, CatalogPhotoCreditStatus.Withdrawn, null);

    private Task<HttpOutcome<CatalogPhotoCreditReviewDto>> Change(
        Guid imageId, CatalogPhotoCreditOperation operation, CatalogPhotoCreditStatus status, CatalogPhotoCreditDto? credit)
    {
        if (FailChangesWith is { } failure)
        {
            return Task.FromResult(HttpOutcomeMapper.Status<CatalogPhotoCreditReviewDto>(failure, HttpStatusCode.BadRequest));
        }

        reviews.TryGetValue(imageId, out var current);
        var fields = credit ?? current?.Credit ?? throw new InvalidOperationException("A transition requires a recorded credit.");
        var entry = new CatalogPhotoCreditAuditEntryDto(operation, "sole-admin", DateTimeOffset.UnixEpoch);
        var review = new CatalogPhotoCreditReviewDto(imageId, status, fields, [.. current?.Audit ?? [], entry]);
        reviews[imageId] = review;
        return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, review));
    }
}
