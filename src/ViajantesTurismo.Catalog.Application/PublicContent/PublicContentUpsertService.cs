using SharedKernel.Results;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.PublicContent;

/// <summary>
/// Creates or updates editable public content and persists its publication state.
/// </summary>
public sealed class PublicContentUpsertService(IPublicContentStore store)
{
    /// <summary>
    /// Creates or updates public content from an editor request.
    /// </summary>
    /// <param name="key">The stable public content key.</param>
    /// <param name="request">The editor request.</param>
    /// <param name="isExpectedVersion">Returns whether the editor changed this version of the entry, or null when the editor loaded no entry.</param>
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>
    /// The saved public content, the validation errors, or a conflict when the key or identifier belongs to another entry or the
    /// entry is not the version that the editor changed.
    /// </returns>
    public async ValueTask<Result<EditablePublicContent>> Upsert(
        string key,
        UpsertPublicContentRequest request,
        Func<long, bool>? isExpectedVersion,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var content = CreateContent(key, request);
        if (content.IsFailure)
        {
            return content;
        }

        var stored = await store.GetContent(content.Value.ContentKey, ct).ConfigureAwait(false);
        return stored is null
            ? await Add(content.Value, isExpectedVersion, ct).ConfigureAwait(false)
            : await Replace(stored, content.Value, isExpectedVersion, ct).ConfigureAwait(false);
    }

    private async ValueTask<Result<EditablePublicContent>> Add(EditablePublicContent content, Func<long, bool>? isExpectedVersion, CancellationToken ct)
    {
        if (isExpectedVersion is not null)
        {
            // WHY: The editor changed an entry that is not stored, so no version of it can match.
            return PublicContentErrors.ChangedSinceRead().ConvertError<EditablePublicContent>();
        }

        var added = await store.AddContent(content, ct).ConfigureAwait(false);
        return added.IsFailure ? added.ConvertError<EditablePublicContent>() : Result.Ok(content);
    }

    private async ValueTask<Result<EditablePublicContent>> Replace(
        EditablePublicContent stored, EditablePublicContent replacement, Func<long, bool>? isExpectedVersion, CancellationToken ct)
    {
        if (stored.Id == replacement.Id && isExpectedVersion?.Invoke(stored.Version) is not true)
        {
            var refusal = isExpectedVersion is null ? PublicContentErrors.VersionRequired() : PublicContentErrors.ChangedSinceRead();
            return refusal.ConvertError<EditablePublicContent>();
        }

        var replaced = stored.ReplaceWith(replacement);
        if (replaced.IsFailure)
        {
            return replaced.ConvertError<EditablePublicContent>();
        }

        var updated = await store.UpdateContent(stored, ct).ConfigureAwait(false);
        return updated.IsFailure ? updated.ConvertError<EditablePublicContent>() : Result.Ok(stored);
    }

    private static Result<EditablePublicContent> CreateContent(string key, UpsertPublicContentRequest request)
    {
        if (request.Variants is null)
        {
            return Result.Invalid<EditablePublicContent>(
                "Public content variants must be provided.",
                nameof(UpsertPublicContentRequest.Variants),
                "Variants are required.");
        }

        var variantResults = request.Variants.Select(CreateVariant).ToArray();
        var validationErrors = new ValidationErrors();
        foreach (var variantResult in variantResults.Where(variantResult => variantResult.IsFailure))
        {
            validationErrors.Add(variantResult);
        }

        if (validationErrors.HasErrors)
        {
            return validationErrors.ToResult<EditablePublicContent>();
        }

        var content = EditablePublicContent.Create(
            request.Id,
            key,
            PublicContentCultures.Parse(request.SourceLanguage),
            variantResults.Select(variantResult => variantResult.Value));
        if (content.IsFailure)
        {
            return content;
        }

        var publish = content.Value.PublishIfReady();
        return publish.IsFailure ? publish.ConvertError<EditablePublicContent>() : content;
    }

    private static Result<PublicContentVariant> CreateVariant(PublicContentVariantDto? variant)
    {
        if (variant is null)
        {
            return Result.Invalid<PublicContentVariant>(
                "Public content variants cannot contain null entries.",
                nameof(UpsertPublicContentRequest.Variants),
                "Variants cannot contain null entries.");
        }

        return PublicContentVariant.Create(
            PublicContentCultures.Parse(variant.Language),
            variant.Title,
            variant.Body,
            variant.SeoTitle,
            variant.MetaDescription,
            variant.ShareSummary,
            variant.RequiresHumanReview);
    }
}
