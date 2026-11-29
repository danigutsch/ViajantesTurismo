using Npgsql;
using SharedKernel.IntegrationTesting;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses archive recovery at the governed Catalog forward migration boundary.</summary>
[TestScope(TestScope.Integration)]
public sealed class CatalogRolloutArchivePostgreSqlTests(ITestOutputHelper output)
{
    [Fact(Explicit = true)]
    public async Task Catalog_predecessor_is_restored_after_the_governed_forward_sequence()
    {
        // Arrange
        const string context = "catalog";
        const string journal = "governed_migration_catalog";
        var ct = TestContext.Current.CancellationToken;
        var fixture = await CatalogRolloutArchiveFixture.Connect(ct);
        await using var pool = fixture.CreatePool();
        var source = await pool.Create(ct);
        await using var rollout = new MigrationExecutionPostgreSqlScenario(source);
        await using var target = await pool.Create(ct);
        await using var workspace = TestWorkspace.Create("vt-catalog-rollout-archive");
        await rollout.Provision(ct);
        await rollout.GrantBaselineCreation(asBranding: false, ct);
        await rollout.ProvisionSharedBranding(ct);
        await rollout.ProvisionCatalogEventStoreSchema(ct);
        var baseline = await MigrationBaselineFixture.WriteManifest(rollout, context, ct, journal);
        var initialized = await rollout.Run(baseline, ct);
        initialized.Error.ShouldBe(string.Empty);
        initialized.ExitCode.ShouldBe(0);
        await using var owner = await rollout.OpenMigrationOwner(asBranding: false, ct);
        await MigrationBaselineFixture.SeedPredecessor(context, owner, ct);
        await rollout.GrantWorkflowCorrelationExpansion(asBranding: false, ct);
        await rollout.ProvisionCatalogTourRuntime(ct);
        var predecessor = await CatalogRolloutArchiveFixture.ReadState(source, ct);
        var previousTour = await CatalogRolloutArchiveFixture.ReadPublishedTour(rollout.RuntimeConnectionString, ct);
        var manifests = await MigrationBaselineFixture.WriteForwardManifests(rollout, context, journal, ct);
        var archiveClient = fixture.CreateArchiveClient();
        var restoredRuntime = new NpgsqlConnectionStringBuilder(rollout.RuntimeConnectionString) { Database = target.DatabaseName };
        await CatalogRolloutArchiveFixture.RevokePublicTemporary(target, ct);

        // Act
        var archive = await archiveClient.Capture(source, workspace, ct);
        foreach (var manifest in manifests)
        {
            if (manifest.Asset == MigrationBaselineFixture.CatalogOperationsSchema)
            {
                await MigrationBaselineFixture.SeedCatalogOperationsPredecessor(owner, ct);
            }

            var applied = await rollout.Run(manifest.Path, ct);
            applied.Error.ShouldBe(string.Empty);
            applied.ExitCode.ShouldBe(0);
        }

        var advanced = await CatalogRolloutArchiveFixture.ReadState(source, ct);
        await using var currentReader = new CatalogMigrationRehearsalReader(rollout.RuntimeConnectionString);
        var currentTour = await currentReader.ReadPublishedTour("fixture-tour", ct);
        await archiveClient.Restore(archive, target, ct);
        var restored = await CatalogRolloutArchiveFixture.ReadState(target, ct);
        var recoveredTour = await CatalogRolloutArchiveFixture.ReadPublishedTour(restoredRuntime.ConnectionString, ct);

        // Assert
        archive.Length.ShouldBeGreaterThan(0L);
        archive.Length.ShouldBeLessThanOrEqualTo((long)CatalogRolloutArchiveFixture.ArchiveLimitBytes);
        archive.TableOfContents.ShouldContain("TABLE public CatalogTourReadModels", StringComparison.Ordinal);
        source.DatabaseName.ShouldNotBe(target.DatabaseName);
        previousTour.ShouldBe(("Passeio histórico", false, false));
        predecessor.GalleryPosition.ShouldBeFalse();
        advanced.GalleryPosition.ShouldBeTrue();
        advanced.AttemptCount.ShouldBeGreaterThan(predecessor.AttemptCount);
        currentTour.Title.ShouldBe(previousTour.Title);
        currentTour.GalleryPosition.ShouldBe(0L);
        restored.ShouldBe(predecessor);
        recoveredTour.ShouldBe(previousTour);
        output.WriteLine($"Catalog predecessor archive SHA-256 {archive.Sha256} ({archive.Length} bytes).");
    }
}
