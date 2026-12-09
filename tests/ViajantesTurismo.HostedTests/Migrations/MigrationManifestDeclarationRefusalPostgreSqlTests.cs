using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks that the governed migration process refuses a manifest whose declarations break a lifecycle rule.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationManifestDeclarationRefusalPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Theory]
    [InlineData("schemaVersion", "2", "Invalid migration identity or manifest version.")]
    [InlineData("migrationId", "\"not an identifier\"", "Invalid migration identity or manifest version.")]
    [InlineData("context", "\"not a context\"", "Invalid migration identity or manifest version.")]
    [InlineData("targetRelease", "\"\"", "Invalid migration identity or manifest version.")]
    [InlineData("sourceReleases", "[]", "Source releases must be valid and unique.")]
    [InlineData("sourceReleases", """["1.0","not a release"]""", "Source releases must be valid and unique.")]
    [InlineData("sourceReleases", """["1.0","1.0"]""", "Source releases must be valid and unique.")]
    [InlineData("sourceReleases", """["0.9"]""", "Source release is outside the manifest window.")]
    [InlineData("recovery/script", """{"path":"recovery.md","sha256":"00"}""", "External recovery declarations cannot include executable SQL.")]
    [InlineData("recovery/timeoutSeconds", "2147484", "Recovery requires bounded statement and lock waits.")]
    [InlineData("recovery/lockTimeoutSeconds", "0", "Recovery requires bounded statement and lock waits.")]
    [InlineData("steps/0", "null", "Migration steps must be objects.")]
    [InlineData("steps/0/order", "0", "Migration steps must be strictly ordered by phase and order.")]
    [InlineData("steps/0/phase", "\"contract\"", "Migration steps must be strictly ordered by phase and order.")]
    [InlineData("steps/1/phase", "\"contract\"", "A migration requires a verification step.")]
    [InlineData("omittedPhases/0", "null", "An omitted phase requires a reason and no steps.")]
    [InlineData("omittedPhases", "[]", "Every phase must have steps or an explicit omission.")]
    [InlineData("steps/0/timeoutSeconds", "0", "Step and lock timeouts must be positive and the lock timeout must fit within the step.")]
    [InlineData("steps/0/lockTimeoutSeconds", "0", "Step and lock timeouts must be positive and the lock timeout must fit within the step.")]
    [InlineData("steps/0/lockTimeoutSeconds", "61", "Step and lock timeouts must be positive and the lock timeout must fit within the step.")]
    [InlineData("steps/0/destructive", "true", "Destructive changes belong to the contract phase.")]
    [InlineData("steps/0/transaction", "\"batched\"", "A batched data step requires a checkpoint identifier.")]
    [InlineData("steps/0/transaction", "\"online\"", "Batched and online steps require a verification script.")]
    [InlineData("steps/0/operation", "\"brandingRevisionBootstrap\"", "Branding bootstrap requires a batched data step in the branding context.")]
    public async Task A_manifest_that_breaks_an_identity_ordering_or_step_rule_is_refused_before_any_database_work(
        string member, string json, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("broken-declaration", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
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
    public async Task A_branding_bootstrap_declared_on_an_atomic_step_is_refused_in_the_branding_context()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("misplaced-bootstrap", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct,
            context: "branding");
        await MigrationExecutionPostgreSqlScenario.ReplaceManifestMember(manifest, "steps/0/operation", "\"brandingRevisionBootstrap\"", ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("Branding bootstrap requires a batched data step in the branding context.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("steps/0/phase", "\"data\"", "Online execution requires a declared index on an expansion step.")]
    [InlineData("steps/0/checkpoint", "\"test-checkpoint\"", "Online execution requires a declared index on an expansion step.")]
    [InlineData("steps/0/onlineIndex", "null", "Online execution requires a declared index on an expansion step.")]
    [InlineData("steps/0/transaction", "\"atomic\"", "An online index declaration requires online transaction mode.")]
    public async Task An_online_step_that_is_not_a_declared_index_expansion_is_refused(string member, string json, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("misdeclared-online", MigrationOnlineTestSteps.Index(), ct);
        await MigrationExecutionPostgreSqlScenario.ReplaceManifestMember(manifest, member, json, ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(MigrationOnlineIndexDeclarationCases.Invalid), MemberType = typeof(MigrationOnlineIndexDeclarationCases))]
    public async Task An_online_index_declaration_outside_the_reviewed_bounds_is_refused(string declaration)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("unbounded-index", MigrationOnlineTestSteps.Index(), ct);
        await MigrationExecutionPostgreSqlScenario.ReplaceManifestMember(manifest, "steps/0/onlineIndex", declaration, ct);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("Invalid online index declaration.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Catalog-1.x")]
    [InlineData("a_context_identifier_that_is_longer_than_a_scoped_journal_can_hold")]
    public async Task A_context_that_cannot_name_a_scoped_journal_is_refused_when_it_declares_one(string context)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("unscoped-context", [new("verify", "SELECT true;")], ct,
            context: context, journalSchema: "governed_migration_" + context);

        // Act
        var refusal = await scenario.Run(manifest, ct);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain("A journal schema must be governed_migration_ followed by the lowercase context identifier", StringComparison.Ordinal);
    }
}
