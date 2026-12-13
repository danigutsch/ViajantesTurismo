using System.Net;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the description of one photo on the accessibility review page. Each update approves it.</summary>
/// <param name="catalog">The Catalog API.</param>
/// <param name="imageId">The photo.</param>
internal sealed class ImageDescriptionRecord(ICatalogToursApiClient catalog, Guid imageId) : IUpdatableRecord<ImageDescription>
{
    /// <summary>Gets the last read of the photo with its entity tag, or null when there was none.</summary>
    public HttpOutcome<CatalogMediaImageDto>? Stored
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Update(ImageDescription request, string entityTag, CancellationToken ct)
    {
        var review = new PublicMediaImageAccessibilityReviewRequest
        {
            Language = request.Language,
            AltText = request.AltText,
            Caption = request.Caption,
            IsDecorative = request.IsDecorative
        };
        var outcome = await catalog.ReviewMediaImageAccessibility(imageId, review, entityTag, ct);
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<ImageDescription>> ReadStored(ImageDescription request, CancellationToken ct)
    {
        Stored = await catalog.GetMediaImage(imageId, ct);
        return Stored.Find(image => ImageDescription.From(image, request.Language));
    }

    /// <inheritdoc />
    public bool AreSame(ImageDescription first, ImageDescription second) => Comparable(first) == Comparable(second);

    /// <summary>Generates a draft that replaces the description while it is still the one that the page shows as stored.</summary>
    /// <param name="loaded">The description that the page loaded.</param>
    /// <param name="entityTag">The entity tag of that photo, or null when the page does not know it.</param>
    /// <param name="ct">Cancels the requests.</param>
    /// <returns>
    /// The photo with the draft. When someone else changed the description, a stale outcome, and <see cref="Stored"/> has the
    /// current photo.
    /// </returns>
    public async Task<HttpOutcome<CatalogMediaImageDto>> GenerateDraft(ImageDescription loaded, string? entityTag, CancellationToken ct)
    {
        var request = new PublicMediaImageAccessibilityDraftRequest { Language = loaded.Language };
        if (entityTag is not null)
        {
            var outcome = await catalog.GenerateMediaImageAccessibilityDraft(imageId, request, entityTag, ct);
            if (outcome.Kind != HttpOutcomeKind.PreconditionFailed)
            {
                return outcome;
            }
        }

        var current = await ReadStored(loaded, ct);
        if (current is not { Kind: HttpOutcomeKind.Succeeded, Value: { } description, ETag: { } currentTag })
        {
            return new HttpOutcome<CatalogMediaImageDto>
            {
                Kind = current.Kind == HttpOutcomeKind.Succeeded ? HttpOutcomeKind.MalformedBody : current.Kind,
                StatusCode = current.StatusCode
            };
        }

        return AreSame(description, loaded)
            ? await catalog.GenerateMediaImageAccessibilityDraft(imageId, request, currentTag, ct)
            : HttpOutcomeMapper.Status<CatalogMediaImageDto>(HttpOutcomeKind.PreconditionFailed, HttpStatusCode.PreconditionFailed);
    }

    private static ImageDescription Comparable(ImageDescription description) => description with
    {
        Language = description.Language.ToUpperInvariant(),
        AltText = description.IsDecorative ? string.Empty : ComparableText.Line(description.AltText),
        Caption = ComparableText.Line(description.Caption)
    };
}
