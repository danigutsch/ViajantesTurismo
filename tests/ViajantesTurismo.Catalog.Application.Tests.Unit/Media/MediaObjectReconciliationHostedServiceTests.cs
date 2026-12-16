
namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class MediaObjectReconciliationHostedServiceTests
{
    [Fact]
    public async Task ExecuteBatch_never_deletes_old_orphans_and_reports_them_without_driving_the_polling_drain()
    {
        // Arrange
        await using var scenario = await MediaObjectReconciliationHostedServiceScenario.CreateWithOldOrphan();

        // Act
        var reconciledObjects = await scenario.ExecuteBatch(TestContext.Current.CancellationToken);

        // Assert
        reconciledObjects.ShouldBe(0);
        scenario.ObjectStore.ObjectKeys.ShouldContain("media/hosted-orphan.jpg");
        scenario.Logger.Records.ShouldContain(record => record.Message.Contains("1 orphan", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteBatch_returns_zero_for_recent_orphans_so_polling_drain_stops()
    {
        // Arrange
        await using var scenario = await MediaObjectReconciliationHostedServiceScenario.CreateWithRecentOrphan();

        // Act
        var reconciledObjects = await scenario.ExecuteBatch(TestContext.Current.CancellationToken);

        // Assert
        reconciledObjects.ShouldBe(0);
        scenario.ObjectStore.ObjectKeys.ShouldContain("media/recent-hosted-orphan.jpg");
    }

    [Fact]
    public async Task ExecuteBatch_returns_zero_for_missing_references_so_polling_drain_stops()
    {
        // Arrange
        await using var scenario = MediaObjectReconciliationHostedServiceScenario.CreateWithMissingObject();

        // Act
        var reconciledObjects = await scenario.ExecuteBatch(TestContext.Current.CancellationToken);

        // Assert
        reconciledObjects.ShouldBe(0);
        scenario.Logger.Records.ShouldContain(record => record.Message.Contains("1 missing", StringComparison.Ordinal));
    }
}
