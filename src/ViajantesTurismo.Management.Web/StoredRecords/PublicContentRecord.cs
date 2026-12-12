using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Management.Web.StoredRecords;

/// <summary>Is the public content entry of the form that adds or edits it.</summary>
/// <param name="content">The content API.</param>
/// <param name="key">The key that the form sends the entry to.</param>
internal sealed class PublicContentRecord(IPublicContentApiClient content, string key)
    : ICreatedRecord<UpsertPublicContentRequest>, IUpdatableRecord<UpsertPublicContentRequest>
{
    /// <summary>Gets the entry that the API returned last with its entity tag, or null when it returned none.</summary>
    public HttpOutcome<PublicContentDto>? Stored
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Create(UpsertPublicContentRequest request, CancellationToken ct)
    {
        var outcome = Keep(await content.SaveContent(key, request, entityTag: null, ct));
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome> Update(UpsertPublicContentRequest request, string entityTag, CancellationToken ct)
    {
        var outcome = Keep(await content.SaveContent(key, request, entityTag, ct));
        return outcome.WithoutValue();
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<UpsertPublicContentRequest>> ReadStored(UpsertPublicContentRequest request, CancellationToken ct)
    {
        var outcome = Keep(await content.GetContent(key, ct));
        return outcome.Find(ToRequest);
    }

    /// <inheritdoc />
    public bool AreSame(UpsertPublicContentRequest first, UpsertPublicContentRequest second) =>
        first.Id == second.Id
        && string.Equals(first.SourceLanguage, second.SourceLanguage, StringComparison.OrdinalIgnoreCase)
        && Comparable(first).SequenceEqual(Comparable(second));

    /// <summary>Returns the stored entry as the values that a form sends.</summary>
    /// <param name="stored">The stored entry.</param>
    public static UpsertPublicContentRequest ToRequest(PublicContentDto stored)
    {
        var request = new UpsertPublicContentRequest
        {
            Id = stored.Id,
            SourceLanguage = stored.SourceLanguage
        };
        foreach (var variant in stored.Variants ?? [])
        {
            request.Variants.Add(variant);
        }

        return request;
    }

    private HttpOutcome<PublicContentDto> Keep(HttpOutcome<PublicContentDto> outcome)
    {
        if (outcome is { Kind: HttpOutcomeKind.Succeeded, Value: not null })
        {
            Stored = outcome;
        }

        return outcome;
    }

    private static IEnumerable<(string, string, string, string, string, string, bool)> Comparable(UpsertPublicContentRequest entry) => entry.Variants
        .Select(variant => (
            Language: variant.Language.ToUpperInvariant(),
            ComparableText.Line(variant.Title),
            ComparableText.Notes(variant.Body),
            ComparableText.Line(variant.SeoTitle),
            ComparableText.Line(variant.MetaDescription),
            ComparableText.Line(variant.ShareSummary),
            variant.RequiresHumanReview))
        .OrderBy(variant => variant.Language, StringComparer.Ordinal);
}
