using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed data-subject request history expansion against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationSubjectRequestHistoryPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Context = "admin";
    private const string MigrationName = "AddSubjectRequestHistory";
    private const string Asset = "admin-subject-request-history";

    [Fact]
    public async Task Governed_subject_request_history_expansion_matches_EF_and_rejects_a_missing_subject_check()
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
        await scope.GrantAdminExpansion(["disposition_history"], [("disposition_history", "entries")], createsSchema: false, ct);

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

        // A fresh manifest reruns verification after the history loses the check that names the subject of each case entry.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            ALTER TABLE disposition_history.entries DROP CONSTRAINT "CK_entries_SubjectRequestNamed";
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_subject_request_history_rollback_restores_the_predecessor_schema_and_history()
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
    public async Task The_EF_rollback_refuses_to_drop_recorded_subject_request_changes()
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
                    ("Id", "Kind", "TargetId", "OccurredAt", "ActorId", "SubjectCustomerId", "SubjectRequestKind")
                VALUES ('0193f0c0-0000-7000-8000-000000000001', 'SubjectRequestOpened', '0193f0c0-0000-7000-8000-000000000002',
                    now(), 'actor-0001', '0193f0c0-0000-7000-8000-000000000005', 'Erasure');
                """, connection);
            await insert.ExecuteNonQueryAsync(ct);
        }

        var before = await MigrationBaselineFixture.Capture(database, ct);

        // Act
        Func<Task> rollback = () => migrator.MigrateAsync(previous, ct);

        // Assert
        var refused = await rollback.ShouldThrow<PostgresException>();
        refused.MessageText.ShouldContain("Data-subject request history exists", StringComparison.Ordinal);
        (await ef.Database.GetAppliedMigrationsAsync(ct)).Last().ShouldBe(target);
        var after = await MigrationBaselineFixture.Capture(database, ct);
        after.DescribeDifferences(before).ShouldBe(string.Empty);
    }

    [Fact]
    public async Task The_subject_check_rejects_a_case_entry_without_its_subject_its_kind_or_its_actor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (_, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        await ef.GetService<IMigrator>().MigrateAsync(target, ct);
        await using var connection = new NpgsqlConnection(database.ConnectionString);
        await connection.OpenAsync(ct);
        await using var withoutSubject = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ActorId", "SubjectRequestKind")
            VALUES ('0193f0c0-0000-7000-8000-000000000003', 'SubjectErasureRequested', '0193f0c0-0000-7000-8000-000000000004',
                now(), 'actor-0001', 'Erasure');
            """, connection);
        await using var withoutKind = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ActorId", "SubjectCustomerId")
            VALUES ('0193f0c0-0000-7000-8000-000000000007', 'SubjectRequestRejected', '0193f0c0-0000-7000-8000-000000000004',
                now(), 'actor-0001', '0193f0c0-0000-7000-8000-000000000005');
            """, connection);
        await using var withoutActor = new NpgsqlCommand("""
            INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "SubjectCustomerId", "SubjectRequestKind")
            VALUES ('0193f0c0-0000-7000-8000-000000000008', 'SubjectAccessExportDelivered', '0193f0c0-0000-7000-8000-000000000004',
                now(), '0193f0c0-0000-7000-8000-000000000005', 'Access');
            """, connection);

        // Act
        Func<Task> writeWithoutSubject = () => withoutSubject.ExecuteNonQueryAsync(ct);
        Func<Task> writeWithoutKind = () => withoutKind.ExecuteNonQueryAsync(ct);
        Func<Task> writeWithoutActor = () => withoutActor.ExecuteNonQueryAsync(ct);

        // Assert
        foreach (var write in new[] { writeWithoutSubject, writeWithoutKind, writeWithoutActor })
        {
            var rejected = await write.ShouldThrow<PostgresException>();
            rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
            rejected.ConstraintName.ShouldBe("CK_entries_SubjectRequestNamed");
        }
    }
}
