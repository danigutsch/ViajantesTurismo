using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Exercises the governed Branding data phase against the application's exact baseline.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationBrandingBootstrapTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string BootstrapOperation = "brandingRevisionBootstrap";
    private const string Journal = "governed_migration_branding";
    private const string CheckInitialRevision = """
        SELECT (SELECT count(*) = 1 FROM branding."BrandingSettings" WHERE "SourceRevision" = 1)
           AND (SELECT count(*) = 1 FROM branding."BrandingSettingsRevisions" WHERE "SourceRevision" = 1)
           AND (SELECT count(*) = 1 AND bool_and("PublishedAt" IS NULL AND "EventType" = 'branding.settings.changed')
                FROM branding.outbox_messages);
        """;
    private const string CheckEmpty = """
        SELECT NOT EXISTS (SELECT FROM branding."BrandingSettings")
           AND NOT EXISTS (SELECT FROM branding."BrandingSettingsRevisions")
           AND NOT EXISTS (SELECT FROM branding.outbox_messages)
           AND NOT EXISTS (SELECT FROM governed_migration_branding.batches);
        """;

    [Fact]
    public async Task Branding_data_materializes_the_initial_revision_and_outbox_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var steps = await BrandingBootstrapInterruptionFixture.Prepare(scope, ct);
        var migration = await scope.WriteManifest(
            "branding-initialize", steps, ct, context: "branding", journalSchema: Journal);
        var alreadyInitialized = await scope.WriteManifest(
            "branding-existing", steps, ct, context: "branding", journalSchema: Journal);

        // Act
        var plan = await scope.Run(migration, ct, action: "plan", asBranding: true);
        plan.Error.ShouldBe(string.Empty);
        plan.ExitCode.ShouldBe(0);
        var applied = await scope.Run(migration, ct, asBranding: true);
        applied.Error.ShouldBe(string.Empty);
        applied.ExitCode.ShouldBe(0);
        var repeated = await scope.Run(migration, ct, asBranding: true);
        var existing = await scope.Run(alreadyInitialized, ct, asBranding: true);
        existing.Error.ShouldBe(string.Empty);
        existing.ExitCode.ShouldBe(0);
        var valid = await scope.Read<bool>(new NpgsqlCommand(CheckInitialRevision), ct);
        var checkpoints = await scope.Read<long>(new NpgsqlCommand("""
            SELECT count(*)
            FROM governed_migration_branding.batches AS b
            JOIN governed_migration_branding.attempts AS a USING (attempt_id)
            WHERE b.finished AND b.source_cursor = 0
              AND ((a.migration_id = 'branding-initialize' AND b.affected_count = 1 AND b.next_cursor = 1)
                OR (a.migration_id = 'branding-existing' AND b.affected_count = 0 AND b.next_cursor = 0));
            """), ct);
        await using var data = await scope.OpenMigrationData(asBranding: true, ct);
        await using var ddl = new NpgsqlCommand("""
            ALTER TABLE branding."BrandingSettings" ADD COLUMN forbidden integer;
            """, data);
        Func<Task> alterAsData = () => ddl.ExecuteNonQueryAsync(ct);
        var deniedDdl = await alterAsData.ShouldThrow<PostgresException>();

        // Assert
        plan.Output.ShouldContain(BootstrapOperation, StringComparison.Ordinal);
        applied.Output.ShouldContain("data 1 completed.", StringComparison.Ordinal);
        repeated.ExitCode.ShouldBe(0);
        repeated.Output.ShouldContain("data 1 already completed.", StringComparison.Ordinal);
        valid.ShouldBeTrue();
        checkpoints.ShouldBe(2);
        deniedDdl.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Fact]
    public async Task Branding_data_resumes_after_a_failed_verification_without_duplicate_events()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        await scope.Provision(ct);
        await scope.ProvisionSharedBranding(ct);
        await scope.GrantBaselineCreation(asBranding: true, ct);
        var baseline = await MigrationBaselineFixture.WriteManifest(scope, "branding", ct, Journal);
        var baselineResult = await scope.Run(baseline, ct, asBranding: true);
        baselineResult.ExitCode.ShouldBe(0);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: true, ct);
        var expansion = await MigrationBaselineFixture.WriteWorkflowCorrelationManifest(scope, "branding", ct, Journal);
        var expansionResult = await scope.Run(expansion, ct, asBranding: true);
        expansionResult.ExitCode.ShouldBe(0);
        await scope.GrantBrandingBootstrap(ct);
        var notReady = await scope.WriteManifest(
            "branding-not-ready",
            [
                new("data", "SELECT false;", "batched", Operation: BootstrapOperation),
                new("verify", CheckInitialRevision)
            ],
            ct, context: "branding", journalSchema: Journal);
        var migration = await scope.WriteManifest(
            "branding-verify-retry",
            [
                new("data", "SELECT true;", "batched",
                    VerifySql: "SELECT ready FROM branding_fixture.bootstrap_gate;",
                    Operation: BootstrapOperation),
                new("verify", CheckInitialRevision)
            ],
            ct, context: "branding", journalSchema: Journal);

        // Act
        var denied = await scope.Run(notReady, ct, asBranding: true);
        denied.ExitCode.ShouldBe(1);
        denied.Error.ShouldContain("precondition_failed", StringComparison.Ordinal);
        var initiallyEmpty = await scope.Read<bool>(new NpgsqlCommand(CheckEmpty), ct);
        await using var owner = await scope.OpenMigrationOwner(asBranding: true, ct);
        await using var rejectInsert = new NpgsqlCommand("""
            ALTER TABLE branding.outbox_messages ADD CONSTRAINT fixture_reject_bootstrap CHECK (false);
            """, owner);
        await rejectInsert.ExecuteNonQueryAsync(ct);
        var rejectedInsert = await scope.Run(migration, ct, asBranding: true);
        var rolledBack = await scope.Read<bool>(new NpgsqlCommand(CheckEmpty), ct);
        await using var allowInsert = new NpgsqlCommand("""
            ALTER TABLE branding.outbox_messages DROP CONSTRAINT fixture_reject_bootstrap;
            """, owner);
        await allowInsert.ExecuteNonQueryAsync(ct);
        var failed = await scope.Run(migration, ct, asBranding: true);
        var committed = await scope.Read<bool>(new NpgsqlCommand(CheckInitialRevision), ct);
        _ = await scope.Read<bool>(new NpgsqlCommand("UPDATE branding_fixture.bootstrap_gate SET ready = true RETURNING ready;"), ct);
        var resumed = await scope.Run(migration, ct, asBranding: true);
        var after = await scope.Read<bool>(new NpgsqlCommand(CheckInitialRevision), ct);

        // Assert
        initiallyEmpty.ShouldBeTrue();
        rejectedInsert.ExitCode.ShouldBe(1);
        rejectedInsert.Error.ShouldContain(PostgresErrorCodes.CheckViolation, StringComparison.Ordinal);
        rolledBack.ShouldBeTrue();
        failed.Error.ShouldContain("verification_failed", StringComparison.Ordinal);
        failed.ExitCode.ShouldBe(1);
        committed.ShouldBeTrue();
        resumed.ExitCode.ShouldBe(0);
        after.ShouldBeTrue();
    }

    [Fact]
    public async Task Branding_data_resumes_the_reviewed_bootstrap_after_checkpoint_interruption()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var steps = await BrandingBootstrapInterruptionFixture.Prepare(scope, ct);
        var manifest = await scope.WriteManifest(
            "branding-bootstrap-interruption", steps, ct, context: "branding", journalSchema: Journal);
        var original = await BrandingBootstrapInterruptionFixture.ReadCurrent(scope, ct);

        // Act
        var interrupted = await BrandingBootstrapInterruptionFixture.Interrupt(scope, manifest, ct);
        var rolledBack = await scope.Read<bool>(new NpgsqlCommand(CheckEmpty), ct);
        var afterInterruption = await BrandingBootstrapInterruptionFixture.ReadCurrent(scope, ct);
        var resumed = await scope.Run(manifest, ct, asBranding: true);
        var afterResume = await BrandingBootstrapInterruptionFixture.ReadCurrent(scope, ct);
        var replayed = await scope.Run(manifest, ct, asBranding: true);
        var afterReplay = await BrandingBootstrapInterruptionFixture.ReadCurrent(scope, ct);
        var materialized = await scope.Read<bool>(new NpgsqlCommand(CheckInitialRevision), ct);
        var checkpoint = await scope.Read<bool>(new NpgsqlCommand("""
            SELECT count(*) = 1 AND bool_and(source_cursor = 0 AND next_cursor = 1 AND affected_count = 1 AND finished)
            FROM governed_migration_branding.batches;
            """), ct);
        var attempts = await scope.Read<string>(new NpgsqlCommand("""
            SELECT string_agg(phase || ':' || state, ',' ORDER BY attempt_id)
            FROM governed_migration_branding.attempts
            WHERE context = 'branding' AND migration_id = 'branding-bootstrap-interruption';
            """), ct);

        // Assert
        original.ShouldBeNull();
        interrupted.ExitCode.ShouldBe(1);
        interrupted.Error.ShouldContain("data 1 failed (", StringComparison.Ordinal);
        rolledBack.ShouldBeTrue();
        afterInterruption.ShouldBeNull();
        resumed.Error.ShouldBe(string.Empty);
        resumed.ExitCode.ShouldBe(0);
        var first = afterResume.ShouldNotBeNull();
        first.SourceRevision.ShouldBe(1L);
        first.SourceEpoch.ShouldNotBe(Guid.Empty);
        replayed.Error.ShouldBe(string.Empty);
        replayed.ExitCode.ShouldBe(0);
        replayed.Output.ShouldContain("data 1 already completed.", StringComparison.Ordinal);
        replayed.Output.ShouldContain("verify 2 already completed.", StringComparison.Ordinal);
        var replay = afterReplay.ShouldNotBeNull();
        (replay.SourceEpoch, replay.SourceRevision).ShouldBe((first.SourceEpoch, first.SourceRevision));
        materialized.ShouldBeTrue();
        checkpoint.ShouldBeTrue();
        attempts.ShouldBe("data:failed,data:completed,verify:completed");
    }

    [Theory]
    [InlineData("catalog", "data", "batched")]
    [InlineData("branding", "expand", "atomic")]
    [InlineData("branding", "data", "atomic")]
    public async Task Branding_bootstrap_requires_a_batched_data_step_in_the_branding_context(
        string context, string phase, string transaction)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var migration = await scope.WriteManifest(
            "branding-wrong-scope",
            [new(phase, "SELECT true;", transaction, Operation: BootstrapOperation), new("verify", "SELECT true;")],
            ct, context: context);

        // Act
        var plan = await scope.Run(migration, ct, action: "plan");

        // Assert
        plan.ExitCode.ShouldBe(1);
        plan.Error.ShouldContain("requires a batched data step in the branding context", StringComparison.Ordinal);
    }
}
