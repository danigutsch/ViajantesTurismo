using System.Text.Json.Nodes;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.MigrationService.GovernedMigrations;

namespace ViajantesTurismo.Admin.UnitTests.MigrationService;

public sealed class MigrationExecutionReportTests
{
    [Theory]
    [InlineData("--report")]
    [InlineData("--report", " ")]
    [InlineData("--report", "first.json", "--report", "second.json")]
    public async Task The_report_option_requires_exactly_one_path(params string[] options)
    {
        // Arrange
        using var fixture = new MigrationPlanFixture();

        // Act
        var (exitCode, output, error) = await fixture.Execute(TestContext.Current.CancellationToken, options);

        // Assert
        exitCode.ShouldBe(2);
        error.ShouldContain("execute <manifest> --from <source-release> [--report <path>]", StringComparison.Ordinal);
        output.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_existing_report_is_kept_and_execution_stops_before_reading_connection_settings()
    {
        // Arrange
        using var fixture = new MigrationPlanFixture();
        await File.WriteAllTextAsync(fixture.ReportPath, "earlier evidence", TestContext.Current.CancellationToken);

        // Act
        var (exitCode, output, error) = await fixture.Execute(TestContext.Current.CancellationToken, "--report", fixture.ReportPath);

        // Assert
        exitCode.ShouldBe(1);
        error.ShouldContain("The migration report path already exists or its directory is missing.", StringComparison.Ordinal);
        output.ShouldBeEmpty();
        var kept = await File.ReadAllTextAsync(fixture.ReportPath, TestContext.Current.CancellationToken);
        kept.ShouldBe("earlier evidence");
    }

    [Fact]
    public async Task A_run_that_fails_before_its_first_step_still_reports_the_selected_steps_as_not_started()
    {
        // Arrange
        using var fixture = new MigrationPlanFixture();

        // Act
        var (exitCode, output, error) = await fixture.Execute(TestContext.Current.CancellationToken, "--report", fixture.ReportPath);

        // Assert
        exitCode.ShouldBe(1);
        error.ShouldContain("Both migration PostgreSQL connection secrets are required.", StringComparison.Ordinal);
        var text = await File.ReadAllTextAsync(fixture.ReportPath, TestContext.Current.CancellationToken);
        var report = JsonNode.Parse(text).ShouldNotBeNull();
        report["action"].ShouldNotBeNull().GetValue<string>().ShouldBe("execute");
        report["context"].ShouldNotBeNull().GetValue<string>().ShouldBe("admin");
        report["migrationId"].ShouldNotBeNull().GetValue<string>().ShouldBe("admin-001");
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("failed");
        report["failureCode"].ShouldNotBeNull().GetValue<string>().ShouldBe("validation");
        var steps = string.Join('|', report["steps"].ShouldNotBeNull().AsArray().Select(static step => string.Join(':',
            step?["id"], step?["timeoutSeconds"], step?["lockTimeoutSeconds"], step?["outcome"])));
        steps.ShouldBe("expand-1:30:5:notStarted|verify-1:30:5:notStarted");
        text.ShouldNotContain("CREATE TABLE", StringComparison.Ordinal);
        output.ShouldContain("report totals steps=2 completed=0 alreadyCompleted=0 failed=0 notStarted=2 affectedRows=0", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_recorder_totals_completed_skipped_failed_and_unreached_steps_and_their_rows()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "report.json");
        var started = new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(started) { AutoAdvance = TimeSpan.FromSeconds(1) };
        var digest = new string('A', 64);
        MigrationStep[] steps =
        [
            new(MigrationPhase.Expand, 1, "one.sql", digest, MigrationTransaction.Atomic, 30, 5, false),
            new(MigrationPhase.Data, 2, "two.sql", digest, MigrationTransaction.Batched, 20, 3, false),
            new(MigrationPhase.Data, 3, "three.sql", digest, MigrationTransaction.Batched, 20, 3, false),
            new(MigrationPhase.Verify, 4, "four.sql", digest, MigrationTransaction.Atomic, 10, 2, false),
        ];
        var manifest = new MigrationManifest(
            1, "catalog-007", "catalog", ["1.0"], "1.1", steps, [],
            new MigrationRecovery(MigrationRecoveryKind.ForwardOnly, new MigrationArtifact("recovery.md", digest)));
        var recorder = new MigrationExecutionRecorder(path, "execute", "1.0", clock);
        using var output = new InvariantStringWriter();
        using var error = new InvariantStringWriter();

        // Act
        recorder.Bind(manifest, digest, steps, recoveryRun: false);
        recorder.Skip(0);
        recorder.Begin(1);
        recorder.End(failure: null, affectedRows: 1500, batches: 2);
        recorder.Begin(2);
        recorder.End("57014", affectedRows: 400, batches: 1);
        var status = await recorder.Write(1, output, error);

        // Assert
        status.ShouldBe(1);
        error.ToString().ShouldBeEmpty();
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldNotBeNull();
        report["startedAt"].ShouldNotBeNull().GetValue<DateTimeOffset>().ShouldBe(started);
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("failed");
        var summary = string.Join('|', report["steps"].ShouldNotBeNull().AsArray().Select(static step => string.Join(':',
            step?["id"], step?["outcome"], step?["failureCode"], step?["affectedRows"], step?["batches"])));
        summary.ShouldBe("expand-1:alreadyCompleted:::|data-2:completed::1500:2|data-3:failed:57014:400:1|verify-4:notStarted:::");
        output.ToString().ShouldContain(
            "report totals steps=4 completed=1 alreadyCompleted=1 failed=1 notStarted=1 affectedRows=1900", StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_interruption_closes_the_running_step_and_marks_the_report_interrupted()
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "report.json");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        var digest = new string('B', 64);
        MigrationStep[] steps =
        [
            new(MigrationPhase.Expand, 1, "one.sql", digest, MigrationTransaction.Atomic, 30, 5, false),
            new(MigrationPhase.Verify, 2, "two.sql", digest, MigrationTransaction.Atomic, 10, 2, false),
        ];
        var manifest = new MigrationManifest(
            1, "catalog-008", "catalog", ["1.0"], "1.1", steps, [],
            new MigrationRecovery(MigrationRecoveryKind.ForwardOnly, new MigrationArtifact("recovery.md", digest)));
        var recorder = new MigrationExecutionRecorder(path, "recover", "1.0", clock);
        using var output = new InvariantStringWriter();
        using var error = new InvariantStringWriter();

        // Act
        recorder.Bind(manifest, digest, steps, recoveryRun: true);
        recorder.Begin(0);
        recorder.Interrupt();
        var status = await recorder.Write(1, output, error);

        // Assert
        status.ShouldBe(1);
        var report = JsonNode.Parse(await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken)).ShouldNotBeNull();
        report["outcome"].ShouldNotBeNull().GetValue<string>().ShouldBe("interrupted");
        var summary = string.Join('|', report["steps"].ShouldNotBeNull().AsArray().Select(static step => string.Join(':',
            step?["id"], step?["phase"], step?["outcome"], step?["failureCode"])));
        summary.ShouldBe("recover-1:recover:failed:cancelled|recover-2:recover:notStarted:");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    public async Task A_report_path_taken_during_the_run_is_kept_and_fails_a_successful_run(int status, int expected)
    {
        // Arrange
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "report.json");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        var digest = new string('C', 64);
        MigrationStep[] steps = [new(MigrationPhase.Expand, 1, "one.sql", digest, MigrationTransaction.Atomic, 30, 5, false)];
        var manifest = new MigrationManifest(
            1, "catalog-009", "catalog", ["1.0"], "1.1", steps, [],
            new MigrationRecovery(MigrationRecoveryKind.ForwardOnly, new MigrationArtifact("recovery.md", digest)));
        var recorder = new MigrationExecutionRecorder(path, "execute", "1.0", clock);
        using var output = new InvariantStringWriter();
        using var error = new InvariantStringWriter();
        recorder.Bind(manifest, digest, steps, recoveryRun: false);
        await File.WriteAllTextAsync(path, "other evidence", TestContext.Current.CancellationToken);

        // Act
        var written = await recorder.Write(status, output, error);

        // Assert
        written.ShouldBe(expected);
        error.ToString().ShouldContain("Cannot write the migration report.", StringComparison.Ordinal);
        output.ToString().ShouldBeEmpty();
        var kept = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);
        kept.ShouldBe("other evidence");
    }
}
