using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Schema;

/// <summary>Verifies the Admin rules that the migrations enforce in PostgreSQL rather than in the EF Core model.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class AdminSchemaPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData("""UPDATE disposition_history.entries SET "ReasonCode" = 'changed';""")]
    [InlineData("DELETE FROM disposition_history.entries;")]
    [InlineData("TRUNCATE disposition_history.entries;")]
    [InlineData("""UPDATE disposition_history.watermarks SET "RecordedBy" = 'changed';""")]
    [InlineData("DELETE FROM disposition_history.watermarks;")]
    [InlineData("TRUNCATE disposition_history.watermarks;")]
    public async Task Disposition_history_rejects_every_change_to_a_recorded_row(string change)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await AdminSchemaPostgreSqlScenario.Create(database.ConnectionString, ct);
        await scenario.RecordDispositionEntry(ct);

        // Act
        Func<Task> write = () => scenario.Execute(change, ct);

        // Assert
        var rejected = await write.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rejected.MessageText.ShouldBe("Document disposition history is append-only.");
    }

    [Theory]
    [InlineData("CK_entries_IdempotencyPurgeNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "IdempotencyScope")
        VALUES ('0193f0c0-0000-7000-8000-000000000003', 'IdempotencyEntryPurged', '0193f0c0-0000-8000-8000-000000000004', now(),
            'admin.documents.generate-contract-draft:booking');
        """)]
    [InlineData("CK_entries_HoldReleaseRequestNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "DocumentLineageId", "OccurredAt", "ActorId")
        VALUES ('0193f0c0-0000-7000-8000-000000000003', 'HoldReleaseWithdrawn', '0193f0c0-0000-7000-8000-000000000004',
            '0193f0c0-0000-7000-8000-000000000005', now(), 'actor-0001');
        """)]
    [InlineData("CK_entries_HoldReleaseRequestNamed", """
        INSERT INTO disposition_history.entries
            ("Id", "Kind", "TargetId", "DocumentLineageId", "OccurredAt", "ActorId", "ReasonCode", "ReleaseRequestId")
        VALUES ('0193f0c0-0000-7000-8000-000000000007', 'HoldReleaseProposed', '0193f0c0-0000-7000-8000-000000000004',
            '0193f0c0-0000-7000-8000-000000000005', now(), 'actor-0001', 'reason.case-closed', '0193f0c0-0000-7000-8000-000000000006');
        """)]
    [InlineData("CK_entries_RevisionFinalizedNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "DocumentLineageId", "OccurredAt", "ReasonCode")
        VALUES ('0193f0c0-0000-7000-8000-000000000003', 'RevisionFinalized', '0193f0c0-0000-7000-8000-000000000004',
            '0193f0c0-0000-7000-8000-000000000005', now(), 'ApprovedRevisionFinalized');
        """)]
    [InlineData("CK_entries_RevisionFinalizedNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ReasonCode", "ContentSha256")
        VALUES ('0193f0c0-0000-7000-8000-000000000007', 'RevisionFinalized', '0193f0c0-0000-7000-8000-000000000004',
            now(), 'ApprovedRevisionFinalized', '9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08');
        """)]
    [InlineData("CK_entries_SubjectRequestNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ActorId", "SubjectRequestKind")
        VALUES ('0193f0c0-0000-7000-8000-000000000003', 'SubjectErasureRequested', '0193f0c0-0000-7000-8000-000000000004',
            now(), 'actor-0001', 'Erasure');
        """)]
    [InlineData("CK_entries_SubjectRequestNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "ActorId", "SubjectCustomerId")
        VALUES ('0193f0c0-0000-7000-8000-000000000007', 'SubjectRequestRejected', '0193f0c0-0000-7000-8000-000000000004',
            now(), 'actor-0001', '0193f0c0-0000-7000-8000-000000000005');
        """)]
    [InlineData("CK_entries_SubjectRequestNamed", """
        INSERT INTO disposition_history.entries ("Id", "Kind", "TargetId", "OccurredAt", "SubjectCustomerId", "SubjectRequestKind")
        VALUES ('0193f0c0-0000-7000-8000-000000000008', 'SubjectAccessExportDelivered', '0193f0c0-0000-7000-8000-000000000004',
            now(), '0193f0c0-0000-7000-8000-000000000005', 'Access');
        """)]
    public async Task Disposition_history_rejects_an_entry_without_the_facts_its_kind_names(string constraint, string insert)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await AdminSchemaPostgreSqlScenario.Create(database.ConnectionString, ct);

        // Act
        Func<Task> write = () => scenario.Execute(insert, ct);

        // Assert
        var rejected = await write.ShouldThrow<PostgresException>();
        rejected.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        rejected.ConstraintName.ShouldBe(constraint);
    }

    [Fact]
    public async Task Reverting_the_migrations_refuses_to_erase_recorded_disposition_history()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await AdminSchemaPostgreSqlScenario.Create(database.ConnectionString, ct);
        await scenario.RecordDispositionEntry(ct);
        var applied = await scenario.ReadAppliedMigrations(ct);

        // Act
        Func<Task> revert = () => scenario.RevertAllMigrations(ct);
        var refused = await revert.ShouldThrow<PostgresException>();
        var retained = await scenario.ReadAppliedMigrations(ct);

        // Assert
        refused.MessageText.ShouldContain("Document disposition history exists", StringComparison.Ordinal);
        retained.ShouldBe(applied);
    }
}
