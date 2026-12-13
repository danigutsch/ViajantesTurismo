using SharedKernel.ObjectStorage;
using System.Diagnostics;
using SharedKernel.AI;
using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Generates and stores human-review-required accessibility text drafts for media images.
/// </summary>
public sealed class MediaImageAccessibilityDraftService(
    IPublicMediaImageStore imageStore,
    IObjectStore objectStore,
    IImageTextGenerator imageTextGenerator,
    TimeProvider? timeProvider = null,
    MediaImageAccessibilityGenerationProvenance? provenance = null)
{
    /// <summary>
    /// Generates and stores AI-assisted draft accessibility text.
    /// </summary>
    /// <param name="edit">The media image as the caller read it, and the permit to change it.</param>
    /// <param name="input">The draft input.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The stored media image with its new version. Nothing is stored when the image changed during the generation.</returns>
    public async ValueTask<Result<PublicMediaImage>> GenerateDraft(
        MediaImageEdit edit, MediaImageAccessibilityDraftInput input, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentNullException.ThrowIfNull(input);

        var language = Validate(input);
        if (language.IsFailure)
        {
            return language.ConvertError<ContentCulture, PublicMediaImage>();
        }

        var source = await OpenSource(edit.Image, ct).ConfigureAwait(false);
        if (source.IsFailure)
        {
            return source.ConvertError<ObjectReadResult, PublicMediaImage>();
        }

        using var readableSource = source.Value;
        var request = new ImageTextGenerationRequest
        {
            Image = readableSource.Content,
            ContentType = readableSource.ContentType,
            Language = PublicContentCultures.ToLanguageTag(language.Value),
            Context = input.Context,
            Latitude = input.Latitude,
            Longitude = input.Longitude
        };
        return await GenerateAndRecord(edit, language.Value, request, ct).ConfigureAwait(false);
    }

    private static Result<ContentCulture> Validate(MediaImageAccessibilityDraftInput input)
    {
        if (input.Language is null)
        {
            return Result.Invalid<ContentCulture>("Draft language is required.", nameof(input.Language), "Draft language is required.");
        }

        if (!PublicContentCultures.IsSupported(input.Language))
        {
            return Result.Invalid<ContentCulture>(
                "Draft language must be a supported culture.",
                nameof(input.Language),
                "Draft language must be a supported culture.");
        }

        return (input.Latitude is null) == (input.Longitude is null)
            ? Result.Ok(input.Language)
            : Result.Invalid<ContentCulture>("Latitude and longitude must be supplied together.", nameof(input.Latitude), "Latitude and longitude must be supplied together.");
    }

    private async ValueTask<Result<ObjectReadResult>> OpenSource(PublicMediaImage image, CancellationToken ct)
    {
        try
        {
            return Result.Ok(await objectStore.OpenRead(image.SourceObjectKey, ct).ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is KeyNotFoundException or FileNotFoundException or DirectoryNotFoundException)
        {
            return Result.NotFound<ObjectReadResult>("Media image source object was not found.");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            return Result.Unavailable<ObjectReadResult>("Media image source object is unavailable.");
        }
    }

    private async ValueTask<Result<PublicMediaImage>> GenerateAndRecord(
        MediaImageEdit edit, ContentCulture language, ImageTextGenerationRequest request, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        var outcome = "failure";
        MediaAccessibilityTelemetry.RecordAttempt(language);
        using var activity = CatalogTelemetry.ActivitySource.StartActivity("catalog.media_accessibility.generate");
        TagProvenance(activity);
        try
        {
            var stored = await GenerateAndStore(edit, language, request, ct).ConfigureAwait(false);
            outcome = stored.IsSuccess ? "success" : outcome;
            return stored;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            outcome = "cancelled";
            throw;
        }
        finally
        {
            activity?.SetTag(CatalogTelemetry.TagOutcome, outcome);
            activity?.SetStatus(outcome == "success" ? ActivityStatusCode.Ok : ActivityStatusCode.Error);
            MediaAccessibilityTelemetry.RecordCompletion(outcome, language, started);
        }
    }

    private void TagProvenance(Activity? activity)
    {
        activity?.SetTag("catalog.media_accessibility.configured_provider", provenance?.Provider ?? "unreported");
        activity?.SetTag("gen_ai.request.model", provenance?.RequestedModel ?? "unreported");
        activity?.SetTag("catalog.media_accessibility.adapter_version", typeof(IImageTextGenerator).Assembly.GetName().Version?.ToString() ?? "unreported");
        activity?.SetTag("catalog.media_accessibility.prompt_version", provenance?.PromptVersion ?? "unreported");
        activity?.SetTag("catalog.media_accessibility.config_version", provenance?.ConfigurationVersion ?? "unreported");
        activity?.SetTag("gen_ai.response.model", "unreported");
    }

    private async ValueTask<Result<PublicMediaImage>> GenerateAndStore(
        MediaImageEdit edit, ContentCulture language, ImageTextGenerationRequest request, CancellationToken ct)
    {
        ImageTextGenerationResult draft;
        try
        {
            draft = await imageTextGenerator.GenerateImageText(request, ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ImageTextGenerationException or InvalidOperationException)
        {
            return Result.Unavailable<PublicMediaImage>("AI image text generation is unavailable.");
        }

        MediaAccessibilityTelemetry.RecordUsage(draft.Usage);
        var result = edit.Image.SetAiDraftAccessibilityText(language, draft.AltText, draft.Caption, (timeProvider ?? TimeProvider.System).GetUtcNow());
        if (result.IsFailure)
        {
            return result.ConvertError<PublicMediaImage>();
        }

        return await edit.SaveTo(imageStore, ct).ConfigureAwait(false);
    }
}
