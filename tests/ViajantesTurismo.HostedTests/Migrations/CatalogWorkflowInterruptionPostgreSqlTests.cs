using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses interruption and resume on the actual Catalog forward schema path.</summary>
[TestScope(TestScope.Integration)]
public sealed class CatalogWorkflowInterruptionPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Catalog_workflow_expansion_resumes_after_the_owner_disconnects_between_tables()
    {
        // Arrange
        const string context = "catalog";
        const string journal = "governed_migration_catalog";
        const string slug = "fixture-tour";
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scope.Provision(ct);
        await scope.GrantBaselineCreation(asBranding: false, ct);
        await scope.ProvisionSharedBranding(ct);
        await scope.ProvisionCatalogEventStoreSchema(ct);
        var baseline = await MigrationBaselineFixture.WriteManifest(scope, context, ct, journal);
        var initialized = await scope.Run(baseline, ct);
        initialized.Error.ShouldBe(string.Empty);
        initialized.ExitCode.ShouldBe(0);
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        var ownerName = owner.UserName.ShouldNotBeNull();
        await MigrationBaselineFixture.SeedPredecessor(context, owner, ct);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: false, ct);
        await scope.ProvisionCatalogTourRuntime(ct);
        var manifests = await MigrationBaselineFixture.WriteForwardManifests(scope, context, journal, ct);
        var workflowIndex = Array.FindIndex(manifests, manifest => manifest.Asset == MigrationBaselineFixture.CatalogWorkflowCorrelation);
        workflowIndex.ShouldBeGreaterThan(0);
        foreach (var manifest in manifests.Take(workflowIndex))
        {
            if (manifest.Asset == MigrationBaselineFixture.CatalogOperationsSchema)
            {
                await MigrationBaselineFixture.SeedCatalogOperationsPredecessor(owner, ct);
            }

            var applied = await scope.Run(manifest.Path, ct);
            applied.Error.ShouldBe(string.Empty);
            applied.ExitCode.ShouldBe(0);
        }

        var workflowPath = manifests[workflowIndex].Path;
        var before = await CatalogWorkflowInterruptionFixture.ReadSchema(scope, ct);
        await using var reader = new CatalogMigrationRehearsalReader(scope.RuntimeConnectionString);
        var originalTour = await reader.ReadPublishedTour(slug, ct);

        // Act
        var interrupted = await CatalogWorkflowInterruptionFixture.InterruptExpansion(scope, ownerName, workflowPath, ct);
        var rolledBack = await CatalogWorkflowInterruptionFixture.ReadSchema(scope, ct);
        var unresolved = await CatalogWorkflowInterruptionFixture.ReadJournal(scope, ct);
        var tourAfterInterruption = await reader.ReadPublishedTour(slug, ct);
        var resumed = await scope.Run(workflowPath, ct);
        var migrated = await CatalogWorkflowInterruptionFixture.ReadSchema(scope, ct);
        var replayed = await scope.Run(workflowPath, ct);
        var finalJournal = await CatalogWorkflowInterruptionFixture.ReadJournal(scope, ct);
        var finalTour = await reader.ReadPublishedTour(slug, ct);

        // Assert
        before.ShouldBe((0L, 0L, false, true));
        interrupted.ShouldBe(1);
        rolledBack.ShouldBe(before);
        unresolved.ShouldBe("expand:started");
        resumed.Error.ShouldBe(string.Empty);
        resumed.ExitCode.ShouldBe(0);
        migrated.ShouldBe((2L, 2L, true, true));
        replayed.Error.ShouldBe(string.Empty);
        replayed.ExitCode.ShouldBe(0);
        replayed.Output.ShouldContain("expand 1 already completed", StringComparison.Ordinal);
        replayed.Output.ShouldContain("verify 2 already completed", StringComparison.Ordinal);
        finalJournal.ShouldBe("expand:failed:interrupted,expand:completed,verify:completed");
        (originalTour.CatalogTourId, originalTour.Title, originalTour.GalleryPosition)
            .ShouldBe((Guid.Parse("51c40197-bb22-41f1-b68f-646ef84a9892"), "Passeio histórico", 0L));
        (tourAfterInterruption.CatalogTourId, tourAfterInterruption.Title, tourAfterInterruption.GalleryPosition)
            .ShouldBe((originalTour.CatalogTourId, originalTour.Title, originalTour.GalleryPosition));
        (finalTour.CatalogTourId, finalTour.Title, finalTour.GalleryPosition)
            .ShouldBe((originalTour.CatalogTourId, originalTour.Title, originalTour.GalleryPosition));
    }
}
