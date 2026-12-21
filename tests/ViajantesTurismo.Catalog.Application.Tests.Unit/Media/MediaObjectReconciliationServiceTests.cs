using ViajantesTurismo.Catalog.Application.Media;
using SharedKernel.Testing.Logging;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class MediaObjectReconciliationServiceTests
{
    [Fact]
    public async Task Reconcile_reports_metadata_keys_missing_from_storage()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();

        // Act
        var report = await scenario.Service.Reconcile(deleteOrphans: false, TestContext.Current.CancellationToken);

        // Assert
        report.MissingObjectKeys.ShouldContain(scenario.Image.SourceObjectKey);
        report.OrphanObjectKeys.ShouldBeEmpty();
        report.DeletedOrphanObjectKeys.ShouldBeEmpty();
        report.FailedDeleteObjectKeys.ShouldBeEmpty();
    }

    [Fact]
    public async Task Reconcile_reports_orphans_without_deleting_by_default()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();
        scenario.StoresSourceObject();
        scenario.StoresOrphan("media/orphan.jpg");

        // Act
        var report = await scenario.Service.Reconcile(deleteOrphans: false, TestContext.Current.CancellationToken);

        // Assert
        report.MissingObjectKeys.ShouldBeEmpty();
        report.ShouldHaveKeptOrphan("media/orphan.jpg");
        scenario.ObjectStore.ObjectKeys.ShouldContain("media/orphan.jpg");
    }

    [Fact]
    public async Task Reconcile_deletes_orphans_only_when_explicitly_requested()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();
        scenario.StoresSourceObject();
        scenario.StoresOrphan("media/orphan.jpg");

        // Act
        var report = await scenario.Service.Reconcile(deleteOrphans: true, TestContext.Current.CancellationToken);

        // Assert
        report.MissingObjectKeys.ShouldBeEmpty();
        report.ShouldHaveDeletedOrphan("media/orphan.jpg");
        scenario.ObjectStore.ObjectKeys.ShouldNotContain("media/orphan.jpg");
        scenario.ObjectStore.CallCount(ObjectStoreOperation.Exists).ShouldBe(0);
    }

    [Fact]
    public async Task Reconcile_preserves_recent_orphans_during_grace_period()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();
        scenario.StoresOrphan("media/recent-orphan.jpg");

        // Act
        var report = await scenario.Service.Reconcile(deleteOrphans: true, TimeSpan.FromDays(1), TestContext.Current.CancellationToken);

        // Assert
        report.ShouldHaveKeptOrphan("media/recent-orphan.jpg");
        scenario.ObjectStore.ObjectKeys.ShouldContain("media/recent-orphan.jpg");
    }

    [Fact]
    public async Task Reconcile_deletes_orphans_after_grace_period()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();
        scenario.StoresOldOrphan("media/old-orphan.jpg");

        // Act
        var report = await scenario.Service.Reconcile(deleteOrphans: true, TimeSpan.FromDays(1), TestContext.Current.CancellationToken);

        // Assert
        report.ShouldHaveDeletedOrphan("media/old-orphan.jpg");
        scenario.ObjectStore.ObjectKeys.ShouldNotContain("media/old-orphan.jpg");
    }

    [Fact]
    [Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
    public async Task Reconcile_records_delete_failures_and_can_retry_later()
    {
        // Arrange
        const string objectKey = "media/traveler@example.com/private.jpg";
        var logger = new RecordingLogger<MediaObjectReconciliationService>();
        var scenario = new MediaReconciliationScenario();
        scenario.StoresOrphan(objectKey);
        scenario.ObjectStore.FailNext(ObjectStoreOperation.Delete, new IOException($"Delete failed for {objectKey}."), objectKey);
        scenario.LogsTo(logger);

        // Act
        var failedReport = await scenario.Service.Reconcile(deleteOrphans: true, TestContext.Current.CancellationToken);
        var retryReport = await scenario.Service.Reconcile(deleteOrphans: true, TestContext.Current.CancellationToken);

        // Assert
        failedReport.FailedDeleteObjectKeys.ShouldContain(objectKey);
        failedReport.DeletedOrphanObjectKeys.ShouldBeEmpty();
        retryReport.DeletedOrphanObjectKeys.ShouldContain(objectKey);
        retryReport.FailedDeleteObjectKeys.ShouldBeEmpty();
        scenario.ObjectStore.ObjectKeys.ShouldNotContain(objectKey);
        var logMessage = logger.Records.Select(record => record.Message).ShouldHaveSingleItem();
        logMessage.ShouldContain(nameof(IOException), StringComparison.Ordinal);
        logMessage.ShouldNotContain(objectKey, StringComparison.Ordinal);
        logger.Records.SelectMany(record => record.State).ShouldNotContain(value => string.Equals(value.Value as string, objectKey, StringComparison.Ordinal));
        logger.Records.Where(record => record.Exception is not null).ShouldBeEmpty();
    }

    [Fact]
    public async Task Reconcile_rejects_negative_orphan_grace_period()
    {
        // Arrange
        var scenario = new MediaReconciliationScenario();

        // Act
        var action = () => scenario.Service.Reconcile(deleteOrphans: true, TimeSpan.FromTicks(-1), TestContext.Current.CancellationToken).AsTask();

        // Assert
        var exception = await action.ShouldThrow<ArgumentOutOfRangeException>();
        exception.ParamName.ShouldBe("orphanGracePeriod");
    }
}
