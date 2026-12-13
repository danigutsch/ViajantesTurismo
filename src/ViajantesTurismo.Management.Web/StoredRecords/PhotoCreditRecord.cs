using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the credit of one photo on the photo credits page.</summary>
/// <param name="credits">The photo credits API.</param>
/// <param name="imageId">The photo.</param>
internal sealed class PhotoCreditRecord(ICatalogPhotoCreditsApiClient credits, Guid imageId)
    : ICreatedRecord<PhotoCreditState>, IUpdatableRecord<PhotoCreditState>
{
    /// <summary>Gets the credit that the API returned last with its entity tag, or null when it returned none.</summary>
    public HttpOutcome<CatalogPhotoCreditReviewDto>? Stored
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Create(PhotoCreditState request, CancellationToken ct)
    {
        var outcome = Keep(await credits.RecordCredit(imageId, request.Credit, entityTag: null, ct));
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Update(PhotoCreditState request, string entityTag, CancellationToken ct)
    {
        var outcome = Keep(request.Status switch
        {
            CatalogPhotoCreditStatus.Approved => await credits.ApproveCredit(imageId, entityTag, ct),
            CatalogPhotoCreditStatus.Published => await credits.PublishCredit(imageId, entityTag, ct),
            CatalogPhotoCreditStatus.Withdrawn => await credits.WithdrawCredit(imageId, entityTag, ct),
            _ => await credits.RecordCredit(imageId, request.Credit, entityTag, ct)
        });
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<PhotoCreditState>> ReadStored(PhotoCreditState request, CancellationToken ct)
    {
        var outcome = Keep(await credits.GetCredit(imageId, ct));
        return outcome.Find(review => new PhotoCreditState(review.Credit, review.Status));
    }

    /// <inheritdoc />
    public bool AreSame(PhotoCreditState first, PhotoCreditState second) =>
        first.Status == second.Status && Comparable(first.Credit) == Comparable(second.Credit);

    private HttpOutcome<CatalogPhotoCreditReviewDto> Keep(HttpOutcome<CatalogPhotoCreditReviewDto> outcome)
    {
        if (outcome is { Kind: HttpOutcomeKind.Succeeded, Value: not null })
        {
            Stored = outcome;
        }

        return outcome;
    }

    private static (string, CatalogPhotoCreditCreatorKind, string, string?, CatalogPhotoCreditLicense, string?) Comparable(CatalogPhotoCreditDto credit) => (
        ComparableText.Line(credit.CreatorName),
        credit.CreatorKind,
        ComparableText.Line(credit.WorkTitle),
        credit.SourceUrl?.AbsoluteUri,
        credit.License,
        credit.LicenseTermsUrl?.AbsoluteUri);
}
