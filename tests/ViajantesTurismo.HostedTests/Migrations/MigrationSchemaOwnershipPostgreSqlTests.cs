using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Checks who may change the application schemas when the initializer runs outside Development.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationSchemaOwnershipPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task The_default_owner_outside_development_fails_closed_and_leaves_unprepared_databases_unchanged()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await MigrationSchemaOwnershipScenario.Create(fixture, ct);
        var before = await scenario.CountApplicationObjects(ct);

        // Act
        var result = await scenario.RunOutsideDevelopment(owner: null, ct);

        // Assert
        result.ExitCode.ShouldBe(1);
        result.Error.Trim().ShouldBe(MigrationSchemaOwnershipScenario.NotAtGovernedState);
        var after = await scenario.CountApplicationObjects(ct);
        after.ShouldBe(before);
    }

    [Fact]
    public async Task The_default_owner_outside_development_accepts_databases_at_the_expected_state_without_changing_them()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await MigrationSchemaOwnershipScenario.Create(fixture, ct);
        var empty = await scenario.CountApplicationObjects(ct);
        var prepared = await scenario.RunOutsideDevelopment(MigrationSchemaOwnershipScenario.RuntimeOwner, ct);
        var before = await scenario.CountApplicationObjects(ct);

        // Act
        var result = await scenario.RunOutsideDevelopment(owner: null, ct);

        // Assert
        prepared.ExitCode.ShouldBe(0);
        before.ShouldBeGreaterThan(empty);
        result.ExitCode.ShouldBe(0);
        result.Error.ShouldBe(string.Empty);
        var after = await scenario.CountApplicationObjects(ct);
        after.ShouldBe(before);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_default_owner_outside_development_rejects_a_database_behind_the_expected_state(bool eventStore)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await MigrationSchemaOwnershipScenario.Create(fixture, ct);
        var prepared = await scenario.RunOutsideDevelopment(MigrationSchemaOwnershipScenario.RuntimeOwner, ct);
        if (eventStore)
        {
            await scenario.DropEventStoreCheckpoints(ct);
        }
        else
        {
            await scenario.ForgetNewestAdminMigration(ct);
        }

        var before = await scenario.CountApplicationObjects(ct);

        // Act
        var result = await scenario.RunOutsideDevelopment(owner: null, ct);

        // Assert
        prepared.ExitCode.ShouldBe(0);
        result.ExitCode.ShouldBe(1);
        result.Error.Trim().ShouldBe(MigrationSchemaOwnershipScenario.NotAtGovernedState);
        var after = await scenario.CountApplicationObjects(ct);
        after.ShouldBe(before);
    }
}
