using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.DatabaseInitializer;

/// <summary>Runs the database initializer executable against PostgreSQL.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class DatabaseInitializerPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Production_runs_bootstrap_branding_once_on_migrated_databases()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var admin = await shared.Databases.Create(ct);
        await using var catalog = await shared.Databases.Create(ct);
        var databases = new DatabaseInitializerDatabases(admin.ConnectionString, catalog.ConnectionString);
        await DatabaseInitializerPostgreSqlScenario.MigrateBranding(catalog.ConnectionString, ct);

        // Act
        var first = await DatabaseInitializerProcess.Run([], databases, ct);
        var second = await DatabaseInitializerProcess.Run([], databases, ct);
        var revisions = await DatabaseInitializerPostgreSqlScenario.CountBrandingRevisions(catalog.ConnectionString, ct);

        // Assert
        first.ExitCode.ShouldBe(0, first.StandardError);
        second.ExitCode.ShouldBe(0, second.StandardError);
        revisions.ShouldBe(1L);
    }

    [Fact]
    public async Task A_run_without_migrations_fails_and_creates_no_schema()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var admin = await shared.Databases.Create(ct);
        await using var catalog = await shared.Databases.Create(ct);

        // Act
        var result = await DatabaseInitializerProcess.Run(
            [], new DatabaseInitializerDatabases(admin.ConnectionString, catalog.ConnectionString), ct);
        var adminTables = await DatabaseInitializerPostgreSqlScenario.CountTables(admin.ConnectionString, ct);
        var catalogTables = await DatabaseInitializerPostgreSqlScenario.CountTables(catalog.ConnectionString, ct);

        // Assert
        result.ExitCode.ShouldBe(1);
        adminTables.ShouldBe(0L);
        catalogTables.ShouldBe(0L);
    }
}
