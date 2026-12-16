using SharedKernel.MalwareScanning;
using SharedKernel.ObjectStorage;
using SharedKernel.Testing.Messaging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Builds <c>MediaImageUploadIntake</c> instances with test doubles and default options.</summary>
internal static class MediaImageUploadIntakeTestFactory
{
    /// <summary>Creates an intake with the given collaborators and options, using default outbox, logger and clock.</summary>
    public static MediaImageUploadIntake Create(
        IMalwareScanner scanner,
        IObjectStore objectStore,
        IPublicMediaImageStore imageStore,
        MediaUploadValidationOptions options) =>
        Create(scanner, objectStore, imageStore, null, options);

    /// <summary>Creates an intake, defaulting any omitted outbox, options, logger or time provider.</summary>
    public static MediaImageUploadIntake Create(
        IMalwareScanner scanner,
        IObjectStore objectStore,
        IPublicMediaImageStore imageStore,
        CapturingIntegrationEventOutbox? outbox = null,
        MediaUploadValidationOptions? options = null,
        ILogger<MediaImageUploadIntake>? logger = null,
        TimeProvider? timeProvider = null)
    {
        var validationOptions = options ?? new MediaUploadValidationOptions();

        return new MediaImageUploadIntake(
            new MediaUploadValidator(validationOptions),
            scanner,
            objectStore,
            new DelegatingMediaImageUploadStore(imageStore),
            outbox ?? new CapturingIntegrationEventOutbox(),
            Options.Create(validationOptions),
            logger ?? NullLogger<MediaImageUploadIntake>.Instance, timeProvider ?? TimeProvider.System);
    }

    /// <summary>Creates an intake over the given upload reservation store, with a default logger and clock.</summary>
    public static MediaImageUploadIntake CreateWithUploadStore(
        IMalwareScanner scanner,
        IObjectStore objectStore,
        IMediaImageUploadStore uploadStore,
        CapturingIntegrationEventOutbox outbox,
        MediaUploadValidationOptions options) =>
        new(
            new MediaUploadValidator(options),
            scanner,
            objectStore,
            uploadStore,
            outbox,
            Options.Create(options),
            NullLogger<MediaImageUploadIntake>.Instance,
            TimeProvider.System);
}
