using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed document disposition history expansion against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationDocumentDispositionHistoryPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Context = "admin";
    private const string MigrationName = "AddDocumentDispositionHistory";
    private const string Asset = "admin-document-disposition-history";
    private const string Schema = "disposition_history";

    [Fact]
    public async Task Governed_disposition_history_expansion_matches_EF_and_rejects_a_missing_append_only_trigger()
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
        await scope.GrantAdminExpansion([], [], createsSchema: true, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineFixture.Capture(database, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineFixture.Capture(database, ct);
        var expandedSchemas = retriedShape.Schemas;
        var expectedSchemas = (await MigrationBaselineFixture.Capture(expected, ct)).Schemas;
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
        retriedShape.DescribeDifferences(await MigrationBaselineFixture.Capture(expected, ct)).ShouldBe(string.Empty);
        expandedSchemas.ShouldBe(expectedSchemas);
        expandedSchemas.ShouldContain(Schema);
        history.ShouldBe(expectedHistory);
        history.Last().ShouldBe(target);

        // A fresh manifest reruns verification after the history loses the trigger that keeps it append-only.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            DROP TRIGGER "TR_entries_AppendOnly" ON disposition_history.entries;
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_disposition_history_rollback_restores_the_predecessor_schema_and_history()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(previous, ct);
        var before = await MigrationBaselineFixture.Capture(database, ct);
        var schemasBefore = before.Schemas;
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(target, ct);
        var expanded = await MigrationBaselineFixture.Capture(database, ct);
        var schemasExpanded = expanded.Schemas;
        await migrator.MigrateAsync(previous, ct);
        var contracted = await MigrationBaselineFixture.Capture(database, ct);
        var schemasAfter = contracted.Schemas;
        var contractedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Assert
        schemasBefore.ShouldNotContain(Schema);
        schemasExpanded.ShouldContain(Schema);
        expanded.ShouldNotBe(before);
        contracted.DescribeDifferences(before).ShouldBe(string.Empty);
        schemasAfter.ShouldBe(schemasBefore);
        contractedHistory.ShouldBe(history);
    }

    [Fact]
    public async Task The_EF_rollback_refuses_to_erase_recorded_disposition_history()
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
                INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt")
                VALUES ('0193f0c0-0000-7000-8000-000000000001', 'AuditRecordPurged', '0193f0c0-0000-7000-8000-000000000002', now());
                """, connection);
            await insert.ExecuteNonQueryAsync(ct);
        }

        // Act
        Func<Task> rollback = () => migrator.MigrateAsync(previous, ct);

        // Assert
        var refused = await rollback.ShouldThrow<PostgresException>();
        refused.MessageText.ShouldContain("Document disposition history exists", StringComparison.Ordinal);
        (await ef.Database.GetAppliedMigrationsAsync(ct)).Last().ShouldBe(target);
        (await MigrationBaselineFixture.Capture(database, ct)).Schemas.ShouldContain(Schema);
    }
}
