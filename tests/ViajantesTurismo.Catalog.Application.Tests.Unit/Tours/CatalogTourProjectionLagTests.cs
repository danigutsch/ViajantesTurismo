using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies how tour changes answer when the tour projection lags behind or disappears from under them.</summary>
public sealed class CatalogTourProjectionLagTests
{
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
