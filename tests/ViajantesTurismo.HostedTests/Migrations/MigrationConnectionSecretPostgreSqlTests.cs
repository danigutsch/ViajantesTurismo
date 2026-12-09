using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks that the governed executor validates its PostgreSQL connection secrets before it opens a session.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationConnectionSecretPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string OwnerVariable = "VT_MIGRATION_OWNER_CONNECTION";
    private const string VerifierVariable = "VT_MIGRATION_VERIFIER_CONNECTION";
    private const string DataVariable = "VT_MIGRATION_DATA_CONNECTION";
    private const string FakeOwner = "Host=db.invalid;Port=5432;Database=fixture;Username=fixture_owner";
    private const string FakeVerifier = "Host=db.invalid;Port=5432;Database=fixture;Username=fixture_check";

    private const string Batch = """
        WITH picked AS (
            SELECT id FROM migration_fixture.backfill WHERE id > $1 ORDER BY id LIMIT LEAST($2, 2)
        ), mutated AS (
            UPDATE migration_fixture.backfill AS b SET updates = updates + 1
            FROM picked WHERE b.id = picked.id RETURNING b.id
        )
        SELECT COALESCE(max(id), $1), count(*)::integer, COALESCE(max(id) >= 3, false) FROM mutated;
        """;

    [Theory]
    [InlineData(" ", FakeVerifier, "Both migration PostgreSQL connection secrets are required.")]
    [InlineData(FakeOwner, "", "Both migration PostgreSQL connection secrets are required.")]
    [InlineData("Host=db-a.invalid,db-b.invalid;Database=fixture;Username=fixture_owner", FakeVerifier,
        "Migration PostgreSQL secrets require one explicit host, database and login.")]
    [InlineData("Database=fixture;Username=fixture_owner", FakeVerifier,
        "Migration PostgreSQL secrets require one explicit host, database and login.")]
    [InlineData("Host=db.invalid;Username=fixture_owner", FakeVerifier,
        "Migration PostgreSQL secrets require one explicit host, database and login.")]
    [InlineData("Host=db.invalid;Database=fixture", FakeVerifier,
        "Migration PostgreSQL secrets require one explicit host, database and login.")]
    [InlineData(FakeOwner, "Host=other.invalid;Port=5432;Database=fixture;Username=fixture_check",
        "Migration logins must connect to the same explicit PostgreSQL target.")]
    [InlineData(FakeOwner, "Host=db.invalid;Port=5433;Database=fixture;Username=fixture_check",
        "Migration logins must connect to the same explicit PostgreSQL target.")]
    [InlineData(FakeOwner, "Host=db.invalid;Port=5432;Database=other;Username=fixture_check",
        "Migration logins must connect to the same explicit PostgreSQL target.")]
    public async Task Owner_and_verifier_secrets_without_one_shared_explicit_target_are_refused_before_connecting(
        string owner, string verifier, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("invalid-secrets", [new("expand", "SELECT 1;"), new("verify", "SELECT true;")], ct);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal) { [OwnerVariable] = owner, [VerifierVariable] = verifier };

        // Act
        var refusal = await scenario.Run(manifest, ct, environment: environment);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
        var journalExists = await scenario.Read<bool>(new NpgsqlCommand("SELECT to_regclass('governed_migration.attempts') IS NOT NULL;"), ct);
        journalExists.ShouldBeFalse();
    }

    [Theory]
    [InlineData("", "A dedicated data migration PostgreSQL connection secret is required.")]
    [InlineData("Host=db.invalid;Port=5432;Database=fixture;Username=fixture_check", "The data migrator requires a separate PostgreSQL login.")]
    [InlineData("Host=db.invalid;Port=5432;Database=other;Username=fixture_data",
        "Migration logins must connect to the same explicit PostgreSQL target.")]
    public async Task A_data_step_without_its_own_login_on_the_same_target_is_refused_before_connecting(string data, string expectedError)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        var manifest = await scenario.WriteManifest("invalid-data-secret",
        [
            new("data", Batch, "batched", VerifySql: "SELECT true;"),
            new("verify", "SELECT true;")
        ], ct);
        var environment = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [OwnerVariable] = FakeOwner,
            [VerifierVariable] = FakeVerifier,
            [DataVariable] = data
        };

        // Act
        var refusal = await scenario.Run(manifest, ct, environment: environment);

        // Assert
        refusal.ExitCode.ShouldBe(1);
        refusal.Error.ShouldContain(expectedError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_owner_secret_that_still_names_the_removed_multiplexing_option_connects_with_a_dedicated_session()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scenario.Provision(ct);
        var manifest = await scenario.WriteManifest("legacy-option",
        [
            new("expand", "CREATE TABLE migration_fixture.entries (position integer PRIMARY KEY);"),
            new("verify", "SELECT true;")
        ], ct);

        // Act
        var result = await scenario.Run(manifest, ct, ownerConnectionOptions: ";Multiplexing=false");

        // Assert
        result.Error.ShouldBe(string.Empty);
        result.ExitCode.ShouldBe(0);
        var created = await scenario.Read<bool>(
            new NpgsqlCommand("SELECT pg_catalog.to_regclass('migration_fixture.entries') IS NOT NULL;"), ct);
        created.ShouldBeTrue();
    }
}
