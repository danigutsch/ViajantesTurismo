using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks the review report the governed executor writes for a rehearsal or execution.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationExecutionReportPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Batch = """
        WITH picked AS (
            SELECT id FROM migration_fixture.backfill WHERE id > $1 ORDER BY id LIMIT LEAST($2, 2)
        ), mutated AS (
            UPDATE migration_fixture.backfill AS b SET updates = updates + 1
            FROM picked WHERE b.id = picked.id RETURNING b.id
        )
        SELECT COALESCE(max(id), $1), count(*)::integer, COALESCE(max(id) >= 3, false) FROM mutated;
        """;

    private const string BatchVerify = "SELECT bool_and(updates = 1) FROM migration_fixture.backfill;";

    [Fact]
    public async Task Writes_each_step_with_its_budgets_timing_outcome_and_row_counts_and_the_overall_totals()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        await scenario.ProvisionBatchData(ct);
        var manifest = await scenario.WriteManifest("reported",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);", TimeoutSeconds: 45, LockTimeoutSeconds: 7),
            new("data", Batch, "batched", TimeoutSeconds: 20, LockTimeoutSeconds: 3, VerifySql: BatchVerify),
            new("verify", BatchVerify, TimeoutSeconds: 10, LockTimeoutSeconds: 2)
        ], ct);
        var path = scenario.ReportPath("first");
        var retryPath = scenario.ReportPath("retry");

        // Act
        var result = await scenario.Run(manifest, ct, report: path);
        var retry = await scenario.Run(manifest, ct, report: retryPath);

        // Assert
        result.ExitCode.ShouldBe(0);
        var bytes = await File.ReadAllBytesAsync(path, ct);
        result.Output.ShouldContain("report sha256 " + Convert.ToHexString(SHA256.HashData(bytes)), StringComparison.Ordinal);
        result.Output.ShouldContain(
            "report totals steps=3 completed=3 alreadyCompleted=0 failed=0 notStarted=0 affectedRows=3", StringComparison.Ordinal);
        var report = JsonNode.Parse(bytes).ShouldNotBeNull();
        report["schemaVersion"].ShouldNotBeNull().GetValue<int>().ShouldBe(1);
        report["action"].ShouldNotBeNull().GetValue<string>().ShouldBe("execute");
        report["context"].ShouldNotBeNull().GetValue<string>().ShouldBe("catalog");
        report["migrationId"].ShouldNotBeNull().GetValue<string>().ShouldBe("reported");
        report["sourceRelease"].ShouldNotBeNull().GetValue<string>().ShouldBe("1.0");
        report["targetRelease"].ShouldNotBeNull().GetValue<string>().ShouldBe("1.1");
        report["manifestSha256"].ShouldNotBeNull().GetValue<string>().Length.ShouldBe(64);
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("completed");
        var steps = report["steps"].ShouldNotBeNull().AsArray();
        var summary = string.Join('|', steps.Select(static step => string.Join(':',
            step?["id"], step?["phase"], step?["order"], step?["transaction"], step?["timeoutSeconds"],
            step?["lockTimeoutSeconds"], step?["outcome"], step?["affectedRows"], step?["batches"], step?["failureCode"])));
        summary.ShouldBe("expand-1:expand:1:atomic:45:7:completed:::|data-2:data:2:batched:20:3:completed:3:2:|verify-3:verify:3:atomic:10:2:completed:::");
        foreach (var step in steps)
        {
            var started = step.ShouldNotBeNull()["startedAt"].ShouldNotBeNull().GetValue<DateTimeOffset>();
            var finished = step["finishedAt"].ShouldNotBeNull().GetValue<DateTimeOffset>();
            finished.ShouldBeGreaterThanOrEqualTo(started);
            step["durationMilliseconds"].ShouldNotBeNull().GetValue<double>().ShouldBeGreaterThanOrEqualTo(0);
            step["scriptSha256"].ShouldNotBeNull().GetValue<string>().Length.ShouldBe(64);
        }

        var totals = report["totals"].ShouldNotBeNull();
        totals["steps"].ShouldNotBeNull().GetValue<int>().ShouldBe(3);
        totals["completed"].ShouldNotBeNull().GetValue<int>().ShouldBe(3);
        totals["affectedRows"].ShouldNotBeNull().GetValue<long>().ShouldBe(3);
        totals["durationMilliseconds"].ShouldNotBeNull().GetValue<double>().ShouldBeGreaterThanOrEqualTo(0);
        retry.ExitCode.ShouldBe(0);
        var repeated = JsonNode.Parse(await File.ReadAllBytesAsync(retryPath, ct)).ShouldNotBeNull();
        var repeatedOutcomes = string.Join(',', repeated["steps"].ShouldNotBeNull().AsArray().Select(static step => step?["outcome"]));
        repeatedOutcomes.ShouldBe("alreadyCompleted,alreadyCompleted,alreadyCompleted");
        repeated["totals"].ShouldNotBeNull()["affectedRows"].ShouldNotBeNull().GetValue<long>().ShouldBe(0);
    }

    [Fact]
    public async Task Reports_a_failed_step_by_code_without_script_text_error_text_or_connection_details()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("report-failure",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("expand", "DO $$ BEGIN RAISE EXCEPTION 'test-owned private payload'; END; $$;"),
            new("verify", "SELECT true;")
        ], ct);
        var path = scenario.ReportPath("failure");

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(1);
        var text = await File.ReadAllTextAsync(path, ct);
        var report = JsonNode.Parse(text).ShouldNotBeNull();
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("failed");
        var summary = string.Join('|', report["steps"].ShouldNotBeNull().AsArray().Select(static step => string.Join(':',
            step?["id"], step?["outcome"], step?["failureCode"], step?["startedAt"] is null ? "unstarted" : "started")));
        summary.ShouldBe("expand-1:completed::started|expand-2:failed:P0001:started|verify-3:notStarted::unstarted");
        var totals = report["totals"].ShouldNotBeNull();
        totals["failed"].ShouldNotBeNull().GetValue<int>().ShouldBe(1);
        totals["notStarted"].ShouldNotBeNull().GetValue<int>().ShouldBe(1);
        text.ShouldNotContain("private payload", StringComparison.Ordinal);
        text.ShouldNotContain("RAISE", StringComparison.OrdinalIgnoreCase);
        text.ShouldNotContain("mig_", StringComparison.Ordinal);
        text.ShouldNotContain("Password", StringComparison.OrdinalIgnoreCase);
        result.Output.ShouldContain(
            "report totals steps=3 completed=1 alreadyCompleted=0 failed=1 notStarted=1 affectedRows=0", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refuses_to_replace_an_existing_report_before_any_step_runs()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("report-kept",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("verify", "SELECT true;")
        ], ct);
        var path = scenario.ReportPath("kept");
        await File.WriteAllTextAsync(path, "earlier evidence", ct);

        // Act
        var result = await scenario.Run(manifest, ct, report: path);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.ShouldContain("The migration report path already exists or its directory is missing.", StringComparison.Ordinal);
        var kept = await File.ReadAllTextAsync(path, ct);
        kept.ShouldBe("earlier evidence");
        var created = await scenario.Read<bool>(
            new NpgsqlCommand("SELECT pg_catalog.to_regclass('migration_fixture.entries') IS NOT NULL;"), ct);
        created.ShouldBeFalse();
    }
}
