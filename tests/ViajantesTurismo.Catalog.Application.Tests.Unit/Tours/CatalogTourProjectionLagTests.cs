using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies how tour changes answer when the tour projection lags behind or disappears from under them.</summary>
public sealed class CatalogTourProjectionLagTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Repeating_a_stored_gallery_stays_pending_while_the_projection_still_shows_another_selection(bool staleCover)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var photo = await scenario.AddPhoto(tour.CatalogTourId, 0, isCover: false, ct);
        var changed = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 1, canPublish: true, ct);
        var projected = changed.Value;
        var other = new CatalogTourGalleryChanged(tour.CatalogTourId, staleCover ? [photo] : [], null, null, null);
        await scenario.ReadModel.UpdateGallery(other, projected.StreamVersion, projected.Position + 1, projected.UpdatedAt, ct);

        // Act
        Func<Task> repeat = async () => _ = await scenario.Service.ChangeGallery(tour.CatalogTourId, [photo], photo, 2, canPublish: true, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        await repeat.ShouldThrow<CatalogTourProjectionPendingException>();
        stream.Count.ShouldBe(2);
    }

    [Fact]
    public async Task A_change_that_needs_no_event_is_not_found_when_the_projection_disappears_before_it_is_read_back()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedDraft("andes-2026", ct);
        var service = scenario.CreateServiceReading(new VanishingCatalogTourReadModelStore(scenario.ReadModel));

        // Act
        var result = await service.Unpublish(tour.CatalogTourId, 1, ct);
        var stream = await scenario.Stream(tour, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        stream.Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_committed_change_stays_pending_when_the_projection_disappears_before_it_is_read_back()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var tour = await scenario.SeedPublished("andes-2026", ct);
        var service = scenario.CreateServiceReading(new VanishingCatalogTourReadModelStore(scenario.ReadModel));

        // Act
        Func<Task> unpublish = async () => _ = await service.Unpublish(tour.CatalogTourId, 3, ct);

        // Assert
        var pending = await unpublish.ShouldThrow<CatalogTourProjectionPendingException>();
        pending.InnerException.ShouldBeOfType<InvalidOperationException>().Message.ShouldBe("The committed Catalog tour projection was not found.");
        var stream = await scenario.Stream(tour, ct);
        stream.Count.ShouldBe(4);
    }
}
