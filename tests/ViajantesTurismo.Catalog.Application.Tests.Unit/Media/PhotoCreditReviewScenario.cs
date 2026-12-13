using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Testing.Infrastructure;
using ReadyImages = ViajantesTurismo.Catalog.Testing.Infrastructure.PublicMediaImageTestFactory;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Wires the photo credit review service to in-memory stores with one ready image.</summary>
internal sealed class PhotoCreditReviewScenario
{
    private readonly TestPublicMediaImageStore images = new();

    private PhotoCreditReviewScenario(Guid imageId)
    {
        ImageId = imageId;
        Service = new PhotoCreditReviewService(Credits, images, new FakeTimeProvider(Now));
    }

    /// <summary>Gets the fixed time of every audited change.</summary>
    public DateTimeOffset Now { get; } = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Gets the seeded image.</summary>
    public Guid ImageId
    {
        get;
    }

    /// <summary>Gets the credit store.</summary>
    public TestPhotoCreditStore Credits { get; } = new();

    /// <summary>Gets the review service under test.</summary>
    public PhotoCreditReviewService Service
    {
        get;
    }

    /// <summary>Creates a scenario with one image and no credit.</summary>
    public static async Task<PhotoCreditReviewScenario> WithImage()
    {
        var image = ReadyImages.CreateReadyImage(
            Guid.CreateVersion7(), "gallery/credit-source.jpg", "gallery/credit-640.jpg", "sha256:credit", "Reviewed photo", 0, true);
        var scenario = new PhotoCreditReviewScenario(image.Id);
        await scenario.images.Upsert(image, GalleryEditPermit.Unrestricted, CancellationToken.None);
        return scenario;
    }

    /// <summary>Creates a scenario whose image has a published credit.</summary>
    public static async Task<PhotoCreditReviewScenario> WithPublishedCredit(string actorId)
    {
        var scenario = await WithImage();
        await scenario.Service.Record(scenario.ImageId, PhotoCreditTestData.Fields(), null, actorId, CancellationToken.None);
        await scenario.Service.Approve(scenario.ImageId, static _ => true, actorId, CancellationToken.None);
        await scenario.Service.Publish(scenario.ImageId, static _ => true, actorId, CancellationToken.None);
        return scenario;
    }
}
