using Microsoft.EntityFrameworkCore;

namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
public sealed class BrandingSourceRevisionTests
{
    [Fact]
    public async Task The_current_snapshot_is_absent_until_settings_are_saved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();

        // Act
        var current = await scenario.CreateStore().GetCurrent(ct);

        // Assert
        current.ShouldBeNull();
    }

    [Fact]
    public async Task The_current_snapshot_carries_the_settings_with_their_epoch_and_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings("Second"), ct);

        // Act
        var current = await scenario.CreateStore().GetCurrent(ct);

        // Assert
        var snapshot = current.ShouldNotBeNull();
        var stored = scenario.ReadSnapshot().Current.ShouldNotBeNull();
        snapshot.Settings.BrandName.ShouldBe("Second");
        snapshot.SourceRevision.ShouldBe(2);
        snapshot.SourceEpoch.ShouldBe(stored.SourceEpoch);
    }

    [Fact]
    public async Task Recovery_cannot_republish_before_revisions_have_started()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();

        // Act
        var republish = () => scenario.CreateStore().RepublishCurrent("projection-lost", "INC-1", "operator@example.test", ct);

        // Assert
        _ = await republish.ShouldThrow<InvalidOperationException>();
        scenario.ReadSnapshot().Outbox.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_rotated_epoch_must_be_new_and_non_empty(bool reuseCurrentEpoch)
    {
        // Arrange
        var epoch = Guid.CreateVersion7();
        var record = BrandingSettingsRecord.StartLineage(BrandingSettingsTestData.CreateSettings(), epoch);

        // Act
        var rotate = () => record.RotateEpoch(reuseCurrentEpoch ? epoch : Guid.Empty);

        // Assert
        rotate.ShouldThrow<ArgumentException>();
        record.SourceEpoch.ShouldBe(epoch);
        record.SourceRevision.ShouldBe(1);
    }

    [Fact]
    public async Task The_host_bootstrap_starts_revisions_from_the_default_settings()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();

        // Act
        await scenario.BootstrapRevisions(ct);

        // Assert
        var snapshot = scenario.ReadSnapshot();
        var current = snapshot.Current.ShouldNotBeNull();
        current.SourceRevision.ShouldBe(1);
        current.BrandName.ShouldBe(BrandingDefaults.CreateDto().BrandName);
        snapshot.Outbox.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Bootstrap_yields_to_a_writer_that_started_revisions_first()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var interceptor = new BootstrapSaveFailureInterceptor();
        using var scenario = BrandingStoreScenario.Create(interceptor);
        var store = scenario.CreateStore();
        interceptor.Arm(() => scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings("Winner"), ct));

        // Act
        var created = await store.Bootstrap(ct);

        // Assert
        created.ShouldBeFalse();
        var snapshot = scenario.ReadSnapshot();
        snapshot.Current.ShouldNotBeNull().BrandName.ShouldBe("Winner");
        snapshot.Revisions.ShouldHaveSingleItem();
        snapshot.Outbox.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Bootstrap_reports_a_persistence_failure_when_no_other_writer_started_revisions()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var interceptor = new BootstrapSaveFailureInterceptor();
        using var scenario = BrandingStoreScenario.Create(interceptor);
        var store = scenario.CreateStore();
        interceptor.Arm();

        // Act
        var bootstrap = () => store.Bootstrap(ct);

        // Assert
        _ = await bootstrap.ShouldThrow<DbUpdateException>();
        scenario.ReadSnapshot().Current.ShouldBeNull();
    }
}
