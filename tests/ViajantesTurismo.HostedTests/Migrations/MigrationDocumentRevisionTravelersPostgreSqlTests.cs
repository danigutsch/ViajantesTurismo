using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed document revision travelers expansion and its backfill against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationDocumentRevisionTravelersPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Predecessor = "20261129045727_AddDocumentIdempotencyPurgeHistory";
    private const string Target = "20261129231901_RecordDocumentRevisionTravelers";
    private const string Asset = "admin-document-revision-travelers";

    [Fact]
    public async Task Governed_revision_travelers_expansion_matches_EF_and_rejects_a_dropped_default()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteAdminExpansionManifest(scope, Asset, ct);
        var drift = await MigrationBaselineFixture.WriteAdminVerificationManifest(scope, Asset, ct);
        await using var expected = await fixture.CreateDatabase(ct);
        await scope.Provision(ct);
        await using var predecessor = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", expected.ConnectionString);
        await predecessor.GetService<IMigrator>().MigrateAsync(Predecessor, ct);
        await ef.GetService<IMigrator>().MigrateAsync(Predecessor, ct);
        var originalShape = await MigrationBaselineFixture.Capture(database, ct);
        var expectedPredecessorShape = await MigrationBaselineFixture.Capture(expected, ct);
        await ef.GetService<IMigrator>().MigrateAsync(Target, ct);
        await scope.GrantAdminExpansion([], [("public", "DocumentDrafts"), ("public", "Booking")], createsSchema: false, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineFixture.Capture(database, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineFixture.Capture(database, ct);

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
        retriedShape.DescribeDifferences(await MigrationBaselineFixture.Capture(expected, ct)).ShouldBe(string.Empty);
        (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray().ShouldBe(
            (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray());

        // A fresh manifest reruns verification after the column loses the default that earlier releases rely on.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            ALTER TABLE public."DocumentDrafts" ALTER COLUMN "TravelerCustomerIds" DROP DEFAULT;
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_governed_expansion_backfills_each_booking_revision_with_the_travelers_its_booking_names_now()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteAdminExpansionManifest(scope, Asset, ct);
        await scope.Provision(ct);
        await using var context = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        var migrator = context.GetService<IMigrator>();

        // The seed is stored through the current Admin model, so it needs the latest schema before the rollback.
        await migrator.MigrateAsync(null, ct);
        var seed = await DocumentRevisionTravelersMigrationSeed.Store(context, ct);
        await migrator.MigrateAsync(Predecessor, ct);
        await scope.GrantAdminExpansion([], [("public", "DocumentDrafts"), ("public", "Booking")], createsSchema: false, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var travelers = await DocumentRevisionTravelersMigrationSeed.ReadTravelers(database, ct);
        var (retryCode, _, retryError) = await scope.Run(manifest, ct);
        var retried = await DocumentRevisionTravelersMigrationSeed.ReadTravelers(database, ct);

        // Assert
        expansionError.ShouldBe(string.Empty);
        expansionCode.ShouldBe(0);
        retryError.ShouldBe(string.Empty);
        retryCode.ShouldBe(0);
        seed.ShouldMatch(travelers);
        seed.ShouldMatch(retried);
    }

    [Fact]
    public async Task The_EF_revision_travelers_rollback_restores_the_predecessor_and_the_migration_backfills_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(Predecessor, ct);
        var before = await MigrationBaselineFixture.Capture(database, ct);
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(Target, ct);
        var expanded = await MigrationBaselineFixture.Capture(database, ct);

        // The seed is stored through the current Admin model, so it needs the latest schema before the rollback.
        await migrator.MigrateAsync(null, ct);
        var seed = await DocumentRevisionTravelersMigrationSeed.Store(ef, ct);
        await migrator.MigrateAsync(Predecessor, ct);
        var contracted = await MigrationBaselineFixture.Capture(database, ct);
        var contractedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        await migrator.MigrateAsync(Target, ct);
        var travelers = await DocumentRevisionTravelersMigrationSeed.ReadTravelers(database, ct);

        // Assert
        expanded.ShouldNotBe(before);
        contracted.DescribeDifferences(before).ShouldBe(string.Empty);
        contractedHistory.ShouldBe(history);
        seed.ShouldMatch(travelers);
    }
}
