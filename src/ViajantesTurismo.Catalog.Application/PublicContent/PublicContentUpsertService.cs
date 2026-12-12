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
    /// <param name="ct">A token to cancel the operation.</param>
    /// <returns>The saved public content, the validation errors, or a conflict when the key or identifier belongs to another entry.</returns>
    public async ValueTask<Result<EditablePublicContent>> Upsert(
        string key,
        UpsertPublicContentRequest request,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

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
        if (publish.IsFailure)
        {
            return publish.ConvertError<EditablePublicContent>();
        }

        var saved = await store.SaveContent(content.Value, ct).ConfigureAwait(false);
        return saved.IsFailure ? saved.ConvertError<EditablePublicContent>() : content;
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
