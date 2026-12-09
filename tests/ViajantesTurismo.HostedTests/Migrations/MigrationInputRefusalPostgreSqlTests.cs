using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks that the governed migration process refuses unusable inputs before it changes a database.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationInputRefusalPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData(new byte[] { 0x20, 0x0A, 0x20 }, "without a BOM or NUL characters")]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF, 0x53, 0x45, 0x4C, 0x45, 0x43, 0x54, 0x20, 0x31, 0x3B }, "without a BOM or NUL characters")]
    [InlineData(new byte[] { 0x53, 0x45, 0x4C, 0x45, 0x43, 0x54, 0x20, 0x31, 0x3B, 0x00 }, "without a BOM or NUL characters")]
    [InlineData(new byte[] { 0x53, 0x45, 0x4C, 0x45, 0x43, 0x54, 0x20, 0xC3, 0x28, 0x3B }, "must be valid UTF-8")]
    public async Task A_step_script_that_is_not_plain_utf8_sql_is_refused_before_any_database_work(byte[] script, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("unusable-script", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        await MigrationExecutionPostgreSqlScenario.ReplaceFirstStepScript(manifest, script, ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
        var journalExists = await scenario.Read<bool>(new NpgsqlCommand("SELECT to_regclass('governed_migration.attempts') IS NOT NULL;"), ct);
        journalExists.ShouldBeFalse();
    }

    [Fact]
    public async Task A_step_timeout_above_the_postgresql_limit_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("timeout-limit",
            [new("expand", "SELECT 1;", TimeoutSeconds: (int.MaxValue / 1000) + 1), new("verify", "SELECT true;")], ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("Migration timeout exceeds the PostgreSQL limit.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_contract_run_is_refused_when_the_manifest_has_no_contract_step()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("no-contract", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        var receipt = await scenario.WriteRetirementContent("no-contract", "{}", ct);

        // Act
        var refusal = await scenario.Run(manifest, ct, action: "contract", retirement: receipt);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("The manifest has no contract step.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "{}", "A protected deployment target is required for contract execution.")]
    [InlineData("synthetic-test", "not json", "Invalid retirement receipt JSON.")]
    [InlineData("synthetic-test", "null", "A governed migration JSON artifact must be an object.")]
    public async Task A_contract_run_is_refused_without_a_protected_target_or_a_readable_receipt(
        string deploymentTarget, string receiptContent, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("contract-refusal",
        [
            new("expand", "SELECT 1;"),
            new("verify", "SELECT true;"),
            new("contract", "SELECT 1;")
        ], ct);
        var receipt = await scenario.WriteRetirementContent("contract-refusal", receiptContent, ct);

        // Act
        var refusal = await scenario.Run(manifest, ct, action: "contract", retirement: receipt, deploymentTarget: deploymentTarget);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
        var journalExists = await scenario.Read<bool>(new NpgsqlCommand("SELECT to_regclass('governed_migration.attempts') IS NOT NULL;"), ct);
        journalExists.ShouldBeFalse();
    }

    [Theory]
    [InlineData("recovery/timeoutSeconds", "0", "Recovery requires bounded statement and lock waits.")]
    [InlineData("recovery/lockTimeoutSeconds", "61", "Recovery requires bounded statement and lock waits.")]
    [InlineData("recovery/verify", """{"path":"recovery.md","sha256":"00"}""", "External recovery declarations cannot include executable SQL.")]
    [InlineData("omittedPhases/0/reason", "\" \"", "An omitted phase requires a reason and no steps.")]
    [InlineData("omittedPhases/1", """{"phase":"data","reason":"Listed twice."}""", "An omitted phase requires a reason and no steps.")]
    public async Task A_manifest_with_an_unbounded_recovery_or_an_unexplained_omission_is_refused(string member, string json, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("invalid-declaration", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        await MigrationExecutionPostgreSqlScenario.ReplaceManifestMember(manifest, member, json, ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
        var journalExists = await scenario.Read<bool>(new NpgsqlCommand("SELECT to_regclass('governed_migration.attempts') IS NOT NULL;"), ct);
        journalExists.ShouldBeFalse();
    }

    [Fact]
    public async Task A_manifest_that_is_not_json_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("not-json", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        await File.WriteAllTextAsync(manifest, "{ not json", ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("Invalid migration manifest JSON.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_manifest_that_does_not_exist_is_reported_as_unreadable_input()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("removed", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        File.Delete(manifest);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("Cannot read the manifest, its artifacts, or the PostgreSQL connection settings.", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Logins_the_server_does_not_know_fail_database_setup_with_the_postgresql_code()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("unknown-logins", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);

        // Act
        var failure = await scenario.Run(manifest, ct);

        // Assert
        failure.ExitCode.ShouldBe(1);
        failure.Error.ShouldContain("Migration database setup failed (28", StringComparison.Ordinal);
        var journalExists = await scenario.Read<bool>(new NpgsqlCommand("SELECT to_regclass('governed_migration.attempts') IS NOT NULL;"), ct);
        journalExists.ShouldBeFalse();
    }

    [Theory]
    [InlineData("plan")]
    [InlineData("plan", "manifest.json")]
    [InlineData("plan", "manifest.json", "--to", "1.0")]
    [InlineData("plan", " ", "--from", "1.0")]
    public async Task A_plan_request_without_a_manifest_and_source_release_returns_usage(params string[] arguments)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var result = await MigrationExecutionPostgreSqlScenario.RunLocalWithoutDatabase(arguments, ct);

        // Assert
        result.ExitCode.ShouldBe(2);
        result.Error.ShouldContain("Usage: plan <manifest> --from <source-release>", StringComparison.Ordinal);
        result.Output.ShouldBe(string.Empty);
    }
}
