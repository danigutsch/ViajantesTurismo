using System.Text.Json.Nodes;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks how the governed executor reads its attempt journal, selects a journal schema, and reports refusals.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationJournalStatePostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_completed_attempt_recorded_with_another_script_digest_stops_the_next_run()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("journal-script-drift",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("verify", "SELECT true;")
        ], ct);
        var first = await scenario.Run(manifest, ct);
        var rewritten = await scenario.Read<int>(new NpgsqlCommand("""
            WITH changed AS (
                UPDATE governed_migration.attempts SET script_sha256 = repeat('0', 64) WHERE phase = 'expand' RETURNING 1
            )
            SELECT count(*)::integer FROM changed;
            """), ct);

        // Act
        var retry = await scenario.Run(manifest, ct);

        // Assert
        first.ExitCode.ShouldBe(0);
        rewritten.ShouldBe(1);
        retry.ExitCode.ShouldBe(1);
        retry.Error.ShouldContain("Migration script drift in the attempt journal.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_step_whose_attempt_is_closed_while_it_runs_rolls_back_and_fails_with_the_journal_state_code()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("journal-closed-attempt",
        [
            new("expand", """
                CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);
                UPDATE governed_migration.attempts SET state = 'failed', finished_at = pg_catalog.clock_timestamp(), failure_code = 'closed'
                WHERE state = 'started';
                """),
            new("verify", "SELECT true;")
        ], ct);

        // Act
        var result = await scenario.Run(manifest, ct);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("expand 1 failed (journal_state).", StringComparison.Ordinal);
        var created = await scenario.Read<bool>(
            new NpgsqlCommand("SELECT pg_catalog.to_regclass('migration_fixture.entries') IS NOT NULL;"), ct);
        created.ShouldBeFalse();
        var history = await scenario.Read<string>(new NpgsqlCommand("""
            SELECT string_agg(state || ':' || failure_code, ',' ORDER BY attempt_id) FROM governed_migration.attempts;
            """), ct);
        history.ShouldBe("failed:journal_state");
    }

    [Theory]
    [InlineData("Catalog-1.x")]
    [InlineData("a_context_identifier_that_is_longer_than_a_scoped_journal_can_hold")]
    public async Task A_context_that_cannot_name_a_scoped_journal_records_its_attempts_in_the_default_journal(string context)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("default-journal-only", [new("verify", "SELECT true;")], ct, context: context);

        // Act
        var result = await scenario.Run(manifest, ct);

        // Assert
        result.Error.ShouldBe(string.Empty);
        result.ExitCode.ShouldBe(0);
        var recorded = new NpgsqlCommand("SELECT string_agg(context, ',') FROM governed_migration.attempts WHERE state = 'completed';");
        var contexts = await scenario.Read<string>(recorded, ct);
        contexts.ShouldBe(context);
    }

    [Fact]
    public async Task A_scoped_journal_is_accepted_beside_a_default_journal_that_holds_only_another_context()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        await scenario.ProvisionSharedBranding(ct);
        var other = await scenario.WriteManifest("other-context", [new("verify", "SELECT true;")], ct, context: "reporting");
        var scoped = await scenario.WriteManifest("scoped-context", [new("verify", "SELECT true;")], ct,
            journalSchema: "governed_migration_catalog");

        // Act
        var otherResult = await scenario.Run(other, ct);
        var scopedResult = await scenario.Run(scoped, ct);

        // Assert
        otherResult.ExitCode.ShouldBe(0);
        scopedResult.Error.ShouldBe(string.Empty);
        scopedResult.ExitCode.ShouldBe(0);
        var scopedContexts = await scenario.Read<string>(
            new NpgsqlCommand("SELECT string_agg(context, ',') FROM governed_migration_catalog.attempts;"), ct);
        scopedContexts.ShouldBe("catalog");
        var defaultContexts = await scenario.Read<string>(
            new NpgsqlCommand("SELECT string_agg(context, ',') FROM governed_migration.attempts;"), ct);
        defaultContexts.ShouldBe("reporting");
    }

    [Fact]
    public async Task An_index_whose_stored_definition_differs_from_its_declaration_is_left_unverified()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        await scenario.ProvisionOnlineData(ct);
        const string sql =
            """CREATE INDEX CONCURRENTLY "online_entries_filtered" ON "migration_fixture"."online_entries" USING btree ("id") WHERE "category" = '10';""";
        var manifest = await scenario.WriteManifest("online-unverified",
        [
            new("expand", sql, "online", OnlineIndex: new
            {
                schema = "migration_fixture",
                table = "online_entries",
                name = "online_entries_filtered",
                columns = new[] { "id" },
                textFilter = new { column = "category", values = new[] { "10" } },
                unique = false
            }),
            new("verify", "SELECT true;")
        ], ct);
        var path = scenario.ReportPath("unverified");

        // Act
        var first = await scenario.Run(manifest, ct);
        var retry = await scenario.Run(manifest, ct, report: path);

        // Assert
        first.ExitCode.ShouldBe(1);
        first.Error.ShouldContain("expand 1 failed (online_index_unverified).", StringComparison.Ordinal);
        retry.ExitCode.ShouldBe(1);
        retry.Error.ShouldContain("expand 1 failed (online_index_conflict).", StringComparison.Ordinal);
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path, ct)).ShouldNotBeNull();
        var step = report["steps"].ShouldNotBeNull().AsArray()[0].ShouldNotBeNull();
        step["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("failed");
        step["failureCode"].ShouldNotBeNull().GetValue<string>().ShouldBe("online_index_conflict");
    }

    [Fact]
    public async Task A_report_for_an_execution_that_leaves_the_contract_step_pending_is_marked_prepared()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("report-prepared",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("verify", "SELECT true;"),
            new("contract", "DROP TABLE migration_fixture.entries;")
        ], ct);
        var path = scenario.ReportPath("prepared");

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("prepared. Contract requires retirement evidence.", StringComparison.Ordinal);
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path, ct)).ShouldNotBeNull();
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("prepared");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_report_path_that_is_a_directory_or_lies_in_a_missing_directory_is_refused(bool existingDirectory)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("report-path",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("verify", "SELECT true;")
        ], ct);
        var path = scenario.ReportPath("occupied");
        if (existingDirectory)
        {
            Directory.CreateDirectory(path);
        }
        else
        {
            path = Path.Combine(path, "missing", "report.json");
        }

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("The migration report path already exists or its directory is missing.", StringComparison.Ordinal);
        var created = await scenario.Read<bool>(
            new NpgsqlCommand("SELECT pg_catalog.to_regclass('migration_fixture.entries') IS NOT NULL;"), ct);
        created.ShouldBeFalse();
    }

    [Fact]
    public async Task A_requested_report_is_not_written_when_the_manifest_cannot_be_read()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("report-unreadable", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        File.Delete(manifest);
        var path = scenario.ReportPath("unreadable");

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("Cannot read the manifest, its artifacts, or the PostgreSQL connection settings.", StringComparison.Ordinal);
        var written = File.Exists(path);
        written.ShouldBeFalse();
    }

    [Fact]
    public async Task A_report_records_the_postgresql_code_when_the_logins_are_unknown_to_the_server()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("report-unknown-logins", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        var path = scenario.ReportPath("unknown-logins");

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("Migration database setup failed (28", StringComparison.Ordinal);
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path, ct)).ShouldNotBeNull();
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("failed");
        var failureCode = report["failureCode"].ShouldNotBeNull().GetValue<string>();
        failureCode.ShouldStartWith("28", StringComparison.Ordinal);
    }
}
