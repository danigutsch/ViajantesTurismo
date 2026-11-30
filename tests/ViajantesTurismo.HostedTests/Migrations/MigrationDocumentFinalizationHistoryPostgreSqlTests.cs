using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed finalization history expansion against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationDocumentFinalizationHistoryPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Context = "admin";
    private const string MigrationName = "AddDocumentFinalizationHistory";
    private const string Asset = "admin-document-finalization-history";

    [Fact]
    public async Task Governed_finalization_history_expansion_matches_EF_and_rejects_a_missing_finalization_check()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteAdminExpansionManifest(scope, Asset, ct);
        var drift = await MigrationBaselineFixture.WriteAdminVerificationManifest(scope, Asset, ct);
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
        await scope.GrantAdminExpansion(["disposition_history"], [("disposition_history", "entries"), ("public", "DocumentLineages")], createsSchema: false, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineFixture.Capture(database, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineFixture.Capture(database, ct);
        var expectedShape = await MigrationBaselineFixture.Capture(expected, ct);
        var history = (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var expectedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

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
        history.ShouldBe(expectedHistory);
        history.Last().ShouldBe(target);

        // A fresh manifest reruns verification after the history loses the check that names each finalization.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            ALTER TABLE disposition_history.entries DROP CONSTRAINT "CK_entries_RevisionFinalizedNamed";
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_finalization_history_rollback_restores_the_predecessor_schema_and_history()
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
        var contractedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Assert
        expanded.ShouldNotBe(before);
        contracted.DescribeDifferences(before).ShouldBe(string.Empty);
        contracted.Schemas.ShouldBe(before.Schemas);
        contractedHistory.ShouldBe(history);
    }

    [Fact]
    public async Task The_EF_rollback_refuses_to_drop_recorded_finalizations()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(target, ct);
        await using (var connection = new NpgsqlConnection(database.ConnectionString))
        {
            await connection.OpenAsync(ct);
            await using var insert = new NpgsqlCommand("""
                INSERT INTO disposition_history.entries
                    ("Id", "Kind", "TargetId", "DocumentLineageId", "OccurredAt", "ReasonCode", "ContentSha256")
                VALUES ('0193f0c0-0000-7000-8000-000000000001', 'RevisionFinalized', '0193f0c0-0000-7000-8000-000000000002',
                    '0193f0c0-0000-7000-8000-000000000005', now(), 'ApprovedRevisionFinalized',
                    '9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08');
                """, connection);
            await insert.ExecuteNonQueryAsync(ct);
        }

        var before = await MigrationBaselineFixture.Capture(database, ct);

        // Act
        Func<Task> rollback = () => migrator.MigrateAsync(previous, ct);

        // Assert
        var refused = await rollback.ShouldThrow<PostgresException>();
        refused.MessageText.ShouldContain("Document finalization history exists", StringComparison.Ordinal);
        (await ef.Database.GetAppliedMigrationsAsync(ct)).Last().ShouldBe(target);
        var after = await MigrationBaselineFixture.Capture(database, ct);
        after.DescribeDifferences(before).ShouldBe(string.Empty);
    }

    [Fact]
    public async Task The_finalization_check_rejects_a_finalization_entry_without_its_digest_or_its_lineage()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (_, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        await ef.GetService<IMigrator>().MigrateAsync(target, ct);
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(ct);
        await using var finalizationWithoutDigest = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "DocumentLineageId", "OccurredAt", "ReasonCode")
            VALUES ('0193f0c0-0000-7000-8000-000000000003', 'RevisionFinalized', '0193f0c0-0000-7000-8000-000000000004',
                '0193f0c0-0000-7000-8000-000000000005', now(), 'ApprovedRevisionFinalized');
            """, connection);
        await using var finalizationWithoutLineage = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ReasonCode", "ContentSha256")
            VALUES ('0193f0c0-0000-7000-8000-000000000007', 'RevisionFinalized', '0193f0c0-0000-7000-8000-000000000004',
                now(), 'ApprovedRevisionFinalized', '9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08');
            """, connection);

        // Act
        Func<Task> writeWithoutDigest = () => finalizationWithoutDigest.ExecuteNonQueryAsync(ct);
        Func<Task> writeWithoutLineage = () => finalizationWithoutLineage.ExecuteNonQueryAsync(ct);

        // Assert
        foreach (var write in new[] { writeWithoutDigest, writeWithoutLineage })
        {
            var rejected = await write.ShouldThrow<PostgresException>();
            rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
            rejected.ConstraintName.ShouldBe("CK_entries_RevisionFinalizedNamed");
        }
    }
}
