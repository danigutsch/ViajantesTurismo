using Microsoft.Extensions.Logging;
using SharedKernel.MalwareScanning;
using SharedKernel.Testing.MalwareScanning;
using SharedKernel.Testing.Messaging;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>
/// Wires the media upload intake over in-memory stores with a clean scanner and builds the uploads sent to it.
/// Named mutations change one collaborator before the first use of <see cref="Intake"/>.
/// </summary>
internal sealed class MediaIntakeScenario
{
    private IMalwareScanner? scannerOverride;
    private IPublicMediaImageStore? imageStoreOverride;
    private MediaUploadValidationOptions options = new();
    private ILogger<MediaImageUploadIntake>? logger;
    private TimeProvider? clock;
    private MediaImageUploadIntake? intake;

    /// <summary>Gets the pending image the image store holds before the upload.</summary>
    internal PublicMediaImage Original
    {
        get;
    } = PublicMediaImageTestFactory.CreatePendingImage(Guid.CreateVersion7(), 1);

    /// <summary>Gets the scanner that records its calls; it reports every upload clean until a mutation replaces it.</summary>
    internal TestMalwareScanner Scanner
    {
        get; private set;
    } = TestMalwareScanner.Clean();

    /// <summary>Gets the object store the intake writes the original to.</summary>
    internal InMemoryObjectStore ObjectStore
    {
        get; private set;
    } = MediaObjectStoreTestFactory.Create();

    /// <summary>Gets the outbox the intake announces the stored original through.</summary>
    internal CapturingIntegrationEventOutbox Outbox
    {
        get;
    } = new();

    /// <summary>Gets the image store that holds <see cref="Original"/> until an upload replaces it.</summary>
    internal InMemoryPublicMediaImageStore Images
    {
        get;
    }

    /// <summary>Gets the upload store that finds an existing image, or null when the intake uses <see cref="Images"/>.</summary>
    internal ExistingImageUploadStore? Uploads
    {
        get; private set;
    }

    /// <summary>Creates a scenario whose scanner is clean and whose stores are empty.</summary>
    internal MediaIntakeScenario()
    {
        Images = new InMemoryPublicMediaImageStore(Original);
    }

    /// <summary>Gets the intake under test, built from the collaborators as they are at the first read.</summary>
    internal MediaImageUploadIntake Intake => intake ??= Build();

    /// <summary>Makes the scanner report the given status.</summary>
    internal void ScannerReturns(MalwareScanStatus status) => Scanner = TestMalwareScanner.Returning(status);

    /// <summary>Makes the scanner throw the exception.</summary>
    internal void ScannerThrows(Exception exception) => Scanner = TestMalwareScanner.Throwing(exception);

    /// <summary>Makes the scan cancel the given request.</summary>
    internal void ScannerCancels(CancellationTokenSource cancellation) => scannerOverride = new CancelingMediaUploadScanner(cancellation);

    /// <summary>Uses the validation options instead of the defaults.</summary>
    internal void ValidatesWith(MediaUploadValidationOptions validation) => options = validation;

    /// <summary>Reports the intake's log records to the logger.</summary>
    internal void LogsTo(ILogger<MediaImageUploadIntake> target) => logger = target;

    /// <summary>Stamps the stored original with the clock's time.</summary>
    internal void RunsAt(TimeProvider time) => clock = time;

    /// <summary>Makes the object store accept writes without keeping the content.</summary>
    internal void ObjectStoreDiscardsWrites() => ObjectStore = new InMemoryObjectStore
    {
        DiscardWrites = true
    };

    /// <summary>Makes saving the image metadata throw the exception.</summary>
    internal void SavingImagesThrows(Exception exception) => imageStoreOverride = new ThrowingPublicMediaImageStore(Original, exception);

    /// <summary>Makes saving the image metadata cancel the given request.</summary>
    internal void SavingImagesCancels(CancellationTokenSource cancellation) => imageStoreOverride = new CancelingPublicMediaImageStore(Original, cancellation);

    /// <summary>Makes every upload find the image an earlier identical upload stored.</summary>
    internal void UploadWasAlreadyStored(PublicMediaImage existing) => Uploads = new ExistingImageUploadStore(existing);

    /// <summary>Creates a request that uploads the content as a JPEG named <c>photo.jpg</c> with one tour link.</summary>
    internal static MediaImageUploadIntakeRequest Request(byte[] content) =>
        Request(content, "photo.jpg", "image/jpeg");

    /// <summary>Creates a request that uploads the content under the file name and declared type with one tour link.</summary>
    internal static MediaImageUploadIntakeRequest Request(byte[] content, string fileName, string contentType) =>
        new(
            Guid.CreateVersion7(),
            new MemoryStream(content),
            fileName,
            contentType,
            content.Length,
            "Cyclists in the mountains",
            [new MediaImageTourLink(Guid.CreateVersion7())]);

    private MediaImageUploadIntake Build()
    {
        if (Uploads is not null)
        {
            return MediaImageUploadIntakeTestFactory.CreateWithUploadStore(scannerOverride ?? Scanner, ObjectStore, Uploads, Outbox, options);
        }

        return MediaImageUploadIntakeTestFactory.Create(
            scannerOverride ?? Scanner, ObjectStore, imageStoreOverride ?? Images, Outbox, options, logger, clock);
    }
}
