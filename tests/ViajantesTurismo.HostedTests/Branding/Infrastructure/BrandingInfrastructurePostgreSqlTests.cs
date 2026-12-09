using SharedKernel.Testing;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.HostedTests.Catalog.Infrastructure.Branding;

namespace ViajantesTurismo.HostedTests.Branding.Infrastructure;

[Trait(TestTraitNames.AreaName, TestAreas.Branding)]
[TestScope(TestScope.Integration)]
public sealed class BrandingInfrastructurePostgreSqlTests(BrandingPostgreSqlMigrationScenario scenario)
    : IClassFixture<BrandingPostgreSqlMigrationScenario>
{
    [Fact]
    public async Task The_reclamation_service_drains_day_old_orphan_logos_across_batches_and_keeps_referenced_and_younger_logos()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Store.Bootstrap(ct);
        var now = new DateTimeOffset(2026, 11, 2, 0, 0, 0, TimeSpan.Zero);
        var gracePeriodStart = now.AddDays(-1);
        var current = BrandingLogo.FromEncodedBytes(new byte[] { 1 });
        var young = BrandingLogo.FromEncodedBytes(new byte[] { 2 });
        await scenario.InsertLogo(current, gracePeriodStart.AddHours(-1), ct);
        await scenario.InsertLogo(young, gracePeriodStart, ct);
        for (byte orphan = 0; orphan < 129; orphan++)
        {
            await scenario.InsertLogo(BrandingLogo.FromEncodedBytes(new byte[] { 3, orphan }), gracePeriodStart.AddTicks(-10), ct);
        }

        await store.Store.ReplaceLogoIfMatch(current, _ => true, ct);

        // Act
        var deletedByBatch = await BrandingInfrastructurePostgreSqlScenario.RunLogoReclamationCycle(scenario, now, ct);

        // Assert
        deletedByBatch.ShouldBe([128, 1, 0]);
        var remaining = await scenario.LogoCount(ct);
        remaining.ShouldBe(2);
        var currentLogo = await store.Store.GetLogo(current.Sha256, ct);
        currentLogo.ShouldNotBeNull();
        var youngLogo = await store.Store.GetLogo(young.Sha256, ct);
        youngLogo.ShouldNotBeNull();
    }

    [Fact]
    public async Task Restoring_a_removed_logo_reuses_its_stored_row_and_commits_a_new_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Store.Bootstrap(ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 4, 5, 6 });
        await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        await store.Store.ReplaceLogoIfMatch(null, _ => true, ct);

        // Act
        var restored = await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);

        // Assert
        var snapshot = restored.ShouldNotBeNull();
        snapshot.SourceRevision.ShouldBe(4);
        snapshot.Settings.LogoUri.ShouldBe(BrandingLogoPath.For(logo.Sha256));
        var logoCount = await scenario.LogoCount(ct);
        logoCount.ShouldBe(1);
        var counts = await scenario.ReadRevisionCounts(ct);
        counts.ShouldBe((4L, 4L, 4L));
    }

    [Fact]
    public async Task A_writer_that_lost_a_logo_revision_still_reads_the_committed_settings()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using (var bootstrap = scenario.CreateStore())
        {
            await bootstrap.Store.Bootstrap(ct);
        }
        await scenario.InsertCompetingRevision(revision: 2, ct);
        await using var writer = scenario.CreateStore();
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 7, 8, 9 });
        var replace = () => writer.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        await replace.ShouldThrow<Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException>();

        // Act
        var current = await writer.Store.GetCurrent(ct);

        // Assert
        var snapshot = current.ShouldNotBeNull();
        snapshot.SourceRevision.ShouldBe(1);
        snapshot.Settings.LogoUri.ShouldBeNull();
    }

    [Fact]
    public async Task The_deployment_bootstrap_refuses_a_transaction_whose_connection_was_closed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);

        // Act
        var bootstrap = () => BrandingInfrastructurePostgreSqlScenario.BootstrapAfterClosingTheConnection(scenario, ct);

        // Assert
        var error = await bootstrap.ShouldThrow<InvalidOperationException>();
        error.Message.ShouldBe("Branding bootstrap requires an active data transaction.");
        var counts = await scenario.ReadRevisionCounts(ct);
        counts.ShouldBe((0L, 0L, 0L));
    }
}
