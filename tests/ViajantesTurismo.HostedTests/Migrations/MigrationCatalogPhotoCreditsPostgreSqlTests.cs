using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed Catalog photo credits expansion against the exact Catalog EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationCatalogPhotoCreditsPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Context = "catalog";
    private const string MigrationName = "AddCatalogPhotoCredits";
    private const string Asset = "catalog-photo-credits";

    [Fact]
    public async Task Governed_photo_credits_expansion_matches_EF_and_rejects_a_unique_status_index()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteCatalogExpansionManifest(scope, Asset, ct);
        var drift = await MigrationBaselineFixture.WriteCatalogVerificationManifest(scope, Asset, ct);
        await using var expected = await fixture.CreateDatabase(ct);
        await scope.Provision(ct);
        await using var predecessor = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, expected.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        await predecessor.GetService<IMigrator>().MigrateAsync(previous, ct);
        await ef.GetService<IMigrator>().MigrateAsync(previous, ct);
        var originalShape = await MigrationBaselineFixture.Capture(database, ct);
        var expectedPredecessorShape = await MigrationBaselineFixture.Capture(expected, ct);
        await ef.GetService<IMigrator>().MigrateAsync(target, ct);
        // The photo credit tables live in the existing public schema, so the owner needs CREATE there and no new schema.
        await scope.GrantAdminExpansion(["public"], [], createsSchema: false, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineFixture.Capture(database, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineFixture.Capture(database, ct);
        var expectedShape = await MigrationBaselineFixture.Capture(expected, ct);
        var governedHistory = (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var efHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Assert
        expansionError.ShouldBe(string.Empty);
        expansionCode.ShouldBe(0);
        retryError.ShouldBe(string.Empty);
        retryCode.ShouldBe(0);
        retryOutput.ShouldContain("expand 1 already completed", StringComparison.Ordinal);
        retryOutput.ShouldContain("verify 2 already completed", StringComparison.Ordinal);
        originalShape.DescribeDifferences(expectedPredecessorShape).ShouldBe(string.Empty);
        expandedShape.ShouldNotBe(originalShape);
        retriedShape.DescribeDifferences(expandedShape).ShouldBe(string.Empty);
        retriedShape.DescribeDifferences(expectedShape).ShouldBe(string.Empty);
        expandedShape.Schemas.ShouldBe(expectedShape.Schemas);
        expandedShape.Schemas.ShouldBe(originalShape.Schemas);
        governedHistory.ShouldBe(efHistory);
        governedHistory[^1].ShouldBe(target);
        governedHistory[^2].ShouldBe(previous);

        // A fresh manifest reruns verification after the status index becomes unique.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            DROP INDEX public."IX_PhotoCredits_Status";
            CREATE UNIQUE INDEX "IX_PhotoCredits_Status" ON public."PhotoCredits" ("Status");
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_photo_credits_rollback_restores_the_predecessor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(previous, ct);
        var before = await MigrationBaselineFixture.Capture(database, ct);
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(target, ct);
        var expanded = await MigrationBaselineFixture.Capture(database, ct);
        await migrator.MigrateAsync(previous, ct);
        var contracted = await MigrationBaselineFixture.Capture(database, ct);
        var restoredHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Assert
        expanded.ShouldNotBe(before);
        contracted.DescribeDifferences(before).ShouldBe(string.Empty);
        contracted.Schemas.ShouldBe(before.Schemas);
        restoredHistory.ShouldBe(history);
    }
}
