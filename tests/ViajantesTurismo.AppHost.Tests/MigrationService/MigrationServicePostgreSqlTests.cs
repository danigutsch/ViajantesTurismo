using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.MigrationService;

/// <summary>Runs the migration service executable against empty PostgreSQL databases.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MigrationServicePostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Production_runs_apply_every_migration_and_bootstrap_branding_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var admin = await shared.Databases.Create(ct);
        await using var catalog = await shared.Databases.Create(ct);
        await using var security = await shared.Databases.Create(ct);
        var databases = new MigrationServiceDatabases(admin.ConnectionString, catalog.ConnectionString, security.ConnectionString);

        // Act
        var first = await MigrationServiceProcess.Run([], databases, ct);
        var second = await MigrationServiceProcess.Run([], databases, ct);
        var migrations = await MigrationServicePostgreSqlScenario.ReadMigrationState(databases, ct);
        var catalogState = await MigrationServicePostgreSqlScenario.ReadCatalogState(catalog.ConnectionString, ct);

        // Assert
        first.ExitCode.ShouldBe(0, first.StandardError);
        second.ExitCode.ShouldBe(0, second.StandardError);
        migrations.Count.ShouldBe(4);
        migrations.Where(static context => !context.Value).Select(static context => context.Key).ShouldBeEmpty();
        catalogState.ShouldBe((1L, 3L));
    }
}
