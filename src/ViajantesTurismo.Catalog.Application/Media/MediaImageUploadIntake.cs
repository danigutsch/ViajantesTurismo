using System.Runtime.InteropServices;
using System.Buffers;
using System.Diagnostics;
using SharedKernel.ObjectStorage;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SharedKernel.ImageIntake;
using SharedKernel.ImageProcessing;
using SharedKernel.InputNormalization;
using SharedKernel.IO;
using SharedKernel.MalwareScanning;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.Application;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain;
using SharedKernel.BuildingBlocks;
using SharedKernel.UploadSanitizing.Images;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>
/// Validates, scans, stores, and records metadata for uploaded original Catalog images.
/// </summary>
public sealed partial class MediaImageUploadIntake(
    IMediaUploadValidator validator,
    IMalwareScanner scanner,
    IObjectStore objectStore,
    IMediaImageUploadStore uploadStore,
    IIntegrationEventOutbox outbox,
    IOptions<MediaUploadValidationOptions> validationOptions,
    ILogger<MediaImageUploadIntake> logger,
    TimeProvider timeProvider)
{
    private const string InvalidUploadMessage = "Media upload is invalid.";

    private const string ScannerUnavailableMessage = "Media upload scanner is unavailable.";

    private const string ScanRejectedMessage = "Media upload did not pass security scanning.";

    private const string GalleryPlacementConflictMessage = "The tour or its gallery changed during this upload, and nothing was saved. Retry the upload.";

    /// <summary>
    /// Largest content a non-seekable upload may hold in memory before it spools to a private temporary file. A seekable upload is
    /// read in place and never reaches this limit. One mebibyte keeps a slow or non-seekable request well below the five mebibyte
    /// upload maximum, so concurrent requests do not each pin a large-object-heap buffer.
    /// </summary>
    internal const int SpoolMemoryThresholdBytes = 1024 * 1024;

    private const string ContentField = "Content";
    private const string ScanStatusField = "Status";

    private const string SignatureMismatchMessage = "File signature does not match the allowed content type.";

    private const string DecodedImageLimitMessage = "Image content could not be decoded or exceeds the configured decoded image limits.";

    private static readonly string ImageTooNarrowMessage = string.Create(
        CultureInfo.InvariantCulture, $"Image must be at least {ContractConstants.MinMediaImageWidth} pixels wide.");

    private readonly MediaUploadValidationOptions options = validationOptions.Value;

    /// <summary>
    /// Accepts an uploaded original image when validation and scanning allow it.
    /// </summary>
    /// <param name="request">The upload intake request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The accepted metadata and any new processing event.</returns>
    public async ValueTask<Result<MediaImageUploadIntakeResult>> Accept(MediaImageUploadIntakeRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Content);
        ArgumentNullException.ThrowIfNull(request.TourLinks);

        if (request.MediaImageId == Guid.Empty)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, "imageId", "Media image id is required.");
        }

        SeekableContent lease;
        try
        {
            lease = await SeekableContent.Create(request.Content, options.MaxLengthBytes, SpoolMemoryThresholdBytes, ct).ConfigureAwait(false);
        }
        catch (InvalidDataException)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return Result.Invalid<MediaImageUploadIntakeResult>(
                InvalidUploadMessage,
                nameof(request.Length),
                $"Upload length must be between 1 and {options.MaxLengthBytes} bytes.");
        }

        await using var ownedLease = lease.ConfigureAwait(false);
        var content = lease.Content;
        var actualLength = content.Length;
        var validationErrors = validator.Validate(new MediaUploadValidationRequest(
            request.FileName,
            request.ContentType,
            actualLength));

        if (request.Length != actualLength)
        {
            validationErrors = AddValidationError(validationErrors, nameof(request.Length), "Upload length must match the received content length.");
        }

        if (validationErrors.Count > 0)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, validationErrors);
        }

        var canonicalContentType = GetCanonicalContentType(request.ContentType);
        var fingerprint = await CreateFingerprint(request, canonicalContentType, content, actualLength, ct).ConfigureAwait(false);
        var intake = await ImageUploadIntake.Process(content, request.ContentType, scanner, IntakeOptions, ct).ConfigureAwait(false);
        if (intake.Status is not ImageIntakeStatus.Accepted)
        {
            return RejectIntake(intake.Status);
        }

        var accepted = intake.Image!;
        if (await uploadStore.FindExisting(request.MediaImageId, fingerprint, ct).ConfigureAwait(false) is { } existing)
        {
            return AnswerWithExisting(existing, request.MediaImageId, accepted.ScanVerdict);
        }

        if (accepted.Width < ContractConstants.MinMediaImageWidth)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, ContentField, ImageTooNarrowMessage);
        }

        return await StoreAccepted(request, accepted, canonicalContentType, fingerprint, ct).ConfigureAwait(false);
    }

    /// <summary>Stores the cleaned original, records its metadata and event, and removes the object again when recording fails.</summary>
    private async ValueTask<Result<MediaImageUploadIntakeResult>> StoreAccepted(
        MediaImageUploadIntakeRequest request, AcceptedImage accepted, string canonicalContentType, string fingerprint, CancellationToken ct)
    {
        var objectKey = CreateOriginalObjectKey(request.MediaImageId, Guid.CreateVersion7(), canonicalContentType);
        var buffer = MemoryMarshal.TryGetArray(accepted.Bytes, out var segment) ? segment : new ArraySegment<byte>(accepted.Bytes.ToArray());
        using var cleaned = new MemoryStream(buffer.Array!, buffer.Offset, buffer.Count, writable: false);
        var checksum = ComputeChecksum(cleaned);
        cleaned.Position = 0;
        var stored = await StoreOriginal(
            ObjectWriteRequest.Create(objectKey, cleaned, canonicalContentType, cleaned.Length, checksum),
            ct).ConfigureAwait(false);
        var imageResult = PublicMediaImage.Create(
            new PublicMediaImageMetadata
            {
                Id = request.MediaImageId,
                SourceObjectKey = stored.ObjectKey,
                Checksum = checksum,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.Length,
                Dimensions = new MediaImageDimensions(accepted.Width, accepted.Height),
                ProcessingStatus = MediaImageProcessingStatus.Pending,
                AltText = request.AltText,
                Caption = request.Caption,
            },
            [],
            request.Tags ?? [],
            request.TourLinks);
        if (imageResult.IsFailure)
        {
            await MediaObjectCompensation.Delete(objectStore, objectKey.Value).ConfigureAwait(false);
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return imageResult.ConvertError<PublicMediaImage, MediaImageUploadIntakeResult>();
        }

        var image = imageResult.Value;
        var originalStoredEvent = new MediaImageOriginalStoredIntegrationEvent(
            Guid.CreateVersion7(),
            timeProvider.GetUtcNow(),
            request.MediaImageId,
            objectKey.Value,
            1);
        try
        {
            await StoreImageEventAndCompensateObject(
                image, fingerprint, request.GalleryPermit, originalStoredEvent, objectKey, ct).ConfigureAwait(false);
        }
        catch (MediaGalleryPlacementConflictException)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.GalleryConflict);
            return Result.Conflict<MediaImageUploadIntakeResult>(GalleryPlacementConflictMessage, ResultErrorCodes.ConcurrencyConflict);
        }
        catch (MediaImageAlreadyStoredException)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.AlreadyCreated);
            return CreationResults.AlreadyCreated().ConvertError<MediaImageUploadIntakeResult>();
        }

        MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.Accepted);
        return Result.Ok(new MediaImageUploadIntakeResult(image, originalStoredEvent, accepted.ScanVerdict));
    }

    private ImageIntakeOptions IntakeOptions => new()
    {
        MaxBytes = options.MaxLengthBytes,
        SpoolMemoryThresholdBytes = SpoolMemoryThresholdBytes,
        DecodeLimits = new ImageProcessingLimits(options.MaxDecodedWidth, options.MaxDecodedHeight, options.MaxDecodedPixelCount),
        AllowAvif = true,
        Hooks = new ImageIntakeHooks
        {
            StageCompleted = RecordStage,
            ScannerFailed = exception => LogScannerFailure(logger, exception.GetType().Name),
        },
    };

    private static void RecordStage(ImageIntakeStage stage, TimeSpan elapsed)
    {
        if (stage is ImageIntakeStage.Scan)
        {
            MediaImageUploadMetrics.RecordStage(MediaImageUploadMetrics.Stage.Scan, elapsed);
        }
    }

    /// <summary>Hashes the original bytes with the normalized request, then returns the content to its start for the intake.</summary>
    private static async ValueTask<string> CreateFingerprint(
        MediaImageUploadIntakeRequest request, string canonicalContentType, Stream content, long length, CancellationToken ct)
    {
        var buffer = ArrayPool<byte>.Shared.Rent((int)length);
        try
        {
            var original = buffer.AsMemory(0, (int)length);
            await content.ReadExactlyAsync(original, ct).ConfigureAwait(false);
            content.Position = 0;
            return MediaImageUploadFingerprint.Create(request, canonicalContentType, original.Span);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private Result<MediaImageUploadIntakeResult> RejectIntake(ImageIntakeStatus status)
    {
        switch (status)
        {
            case ImageIntakeStatus.ScannerUnavailable:
                LogScanDiagnostic(logger, UploadScanVerdict.Unavailable);
                MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.ScannerUnavailable);
                return Result.Unavailable<MediaImageUploadIntakeResult>(ScannerUnavailableMessage);
            case ImageIntakeStatus.ScanRejected:
                LogScanDiagnostic(logger, UploadScanVerdict.Rejected);
                MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.ScanRejected);
                return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, ScanStatusField, ScanRejectedMessage);
            default:
                MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
                return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, ContentField, InvalidContentMessage(status));
        }
    }

    private static string InvalidContentMessage(ImageIntakeStatus status) => status switch
    {
        ImageIntakeStatus.NotAnImage or ImageIntakeStatus.TypeMismatch or ImageIntakeStatus.UnsupportedDeclaredType => SignatureMismatchMessage,
        ImageIntakeStatus.InvalidLength => ImageSanitizer.TooLargeMessage,
        ImageIntakeStatus.DimensionsTooLarge or ImageIntakeStatus.Undecodable => DecodedImageLimitMessage,
        ImageIntakeStatus.Animated => ImageSanitizer.AnimatedMessage,
        _ => ImageSanitizer.MalformedMessage,
    };

    private Result<MediaImageUploadIntakeResult> AnswerWithExisting(PublicMediaImage existing, Guid requestedId, UploadScanVerdict scanVerdict)
    {
        if (existing.Id == requestedId)
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.AlreadyCreated);
            return CreationResults.AlreadyCreated().ConvertError<MediaImageUploadIntakeResult>();
        }

        if (!WithinDecodedLimits(existing.Dimensions))
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.InvalidFile);
            return Result.Invalid<MediaImageUploadIntakeResult>(InvalidUploadMessage, ContentField, DecodedImageLimitMessage);
        }

        MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.Accepted);
        return Result.Ok(new MediaImageUploadIntakeResult(existing, null, scanVerdict));
    }

    private bool WithinDecodedLimits(MediaImageDimensions dimensions) =>
        dimensions.Width <= options.MaxDecodedWidth &&
        dimensions.Height <= options.MaxDecodedHeight &&
        (long)dimensions.Width * dimensions.Height <= options.MaxDecodedPixelCount;

    private async ValueTask<ObjectWriteResult> StoreOriginal(ObjectWriteRequest request, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await objectStore.Put(request, ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception.ShouldHandleAsFailure(ct))
        {
            MediaImageUploadMetrics.RecordAttempt(MediaImageUploadMetrics.Outcome.StorageFailed);
            throw;
        }
        finally
        {
            MediaImageUploadMetrics.RecordStage(MediaImageUploadMetrics.Stage.Store, Stopwatch.GetElapsedTime(started));
        }
    }

    private async ValueTask StoreImageEventAndCompensateObject(
        PublicMediaImage image,
        string fingerprint,
        GalleryEditPermit? permit,
        MediaImageOriginalStoredIntegrationEvent originalStoredEvent,
        ObjectStorageKey objectKey,
        CancellationToken ct)
    {
        try
        {
            await Compensation.CompleteOrCompensate(
                async ct =>
                {
                    await outbox.Enqueue(originalStoredEvent, ct).ConfigureAwait(false);
                    await uploadStore.Add(image, fingerprint, permit, ct).ConfigureAwait(false);
                },
                _ => MediaObjectCompensation.Delete(objectStore, objectKey.Value),
                ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            await MediaObjectCompensation.Delete(objectStore, objectKey.Value).ConfigureAwait(false);

            throw;
        }
    }

    private static string ComputeChecksum(Stream content)
    {
        var hash = SHA256.HashData(content);
        return string.Create(CultureInfo.InvariantCulture, $"sha256:{Convert.ToHexString(hash).ToUpperInvariant()}");
    }

    [LoggerMessage(LogLevel.Warning, "Media upload scanner failed. Failure type: {FailureType}.")]
    private static partial void LogScannerFailure(ILogger logger, string failureType);

    [LoggerMessage(LogLevel.Warning, "Media upload scanner returned {ScanStatus}.")]
    private static partial void LogScanDiagnostic(ILogger logger, UploadScanVerdict scanStatus);

    private static ObjectStorageKey CreateOriginalObjectKey(Guid mediaImageId, Guid uploadAttemptId, string contentType)
        => ObjectStorageKey.From(
            string.Create(CultureInfo.InvariantCulture, $"media/{mediaImageId:N}/original-{uploadAttemptId:N}{GetFileExtension(contentType)}"),
            CatalogDomainLimits.MaxMediaObjectKeyLength);

    /// <summary>
    /// Maps a type allowed by the upload validator to its canonical media type.
    /// </summary>
    private static string GetCanonicalContentType(string contentType) => FindFormat(contentType).MediaType;

    private static string GetFileExtension(string contentType) => $".{FindFormat(contentType).FileExtension}";

    private static RasterImageMediaType FindFormat(string contentType) =>
        RasterImageMediaType.Find(contentType)
        ?? throw new ArgumentOutOfRangeException(nameof(contentType), contentType, "Unsupported image content type.");

    private static Dictionary<string, string[]> AddValidationError(
        IReadOnlyDictionary<string, string[]> errors,
        string field,
        string message)
    {
        var updated = new Dictionary<string, string[]>(errors, StringComparer.Ordinal)
        {
            [field] = errors.TryGetValue(field, out var existing) ? [.. existing, message] : [message]
        };

        return updated;
    }
}
