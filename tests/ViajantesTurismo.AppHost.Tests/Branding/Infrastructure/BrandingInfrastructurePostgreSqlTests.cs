using SharedKernel.Branding;
using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Branding;

namespace ViajantesTurismo.AppHost.Tests.Branding.Infrastructure;

[Trait(TestTraitNames.AreaName, TestAreas.Branding)]
[TestScope(TestScope.Integration)]
public sealed class BrandingInfrastructurePostgreSqlTests(BrandingPostgreSqlMigrationScenario scenario)
    : IClassFixture<BrandingPostgreSqlMigrationScenario>
{
    [Fact]
    public async Task Restoring_a_removed_logo_reuses_its_stored_row_and_commits_a_new_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Bootstrap(ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 4, 5, 6 });
        await store.Revisions.ReplaceLogoIfMatch(logo, _ => true, ct);
        await store.Revisions.ReplaceLogoIfMatch(null, _ => true, ct);

        // Act
        var restored = await store.Revisions.ReplaceLogoIfMatch(logo, _ => true, ct);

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
            await bootstrap.Bootstrap(ct);
        }
        await scenario.InsertCompetingRevision(revision: 2, ct);
        await using var writer = scenario.CreateStore();
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 7, 8, 9 });
        var replace = () => writer.Revisions.ReplaceLogoIfMatch(logo, _ => true, ct);
        await replace.ShouldThrow<BrandingRevisionConflictException>();

        // Act
        var current = await writer.Revisions.GetCurrent(ct);

        // Assert
        var snapshot = current.ShouldNotBeNull();
        snapshot.SourceRevision.ShouldBe(1);
        snapshot.Settings.LogoUri.ShouldBeNull();
    }
}
