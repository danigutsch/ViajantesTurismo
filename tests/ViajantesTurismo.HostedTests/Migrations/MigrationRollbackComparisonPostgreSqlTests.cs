using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Proves that the rollback comparison of the migration rehearsals catches a Down that leaves its schema behind.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationRollbackComparisonPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_Down_that_leaves_its_schema_behind_fails_the_rollback_comparison()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        var migration = new SchemaLeavingMigration();
        var before = await MigrationBaselineFixture.Capture(database, ct);

        // Act
        await migration.ApplyUp(ef, ct);
        var expanded = await MigrationBaselineFixture.Capture(database, ct);
        await migration.ApplyDown(ef, ct);
        var contracted = await MigrationBaselineFixture.Capture(database, ct);
        var differences = contracted.DescribeDifferences(before);

        // Assert
        expanded.ShouldNotBe(before);
        contracted.ShouldNotBe(before);
        contracted.Schemas.ShouldContain(SchemaLeavingMigration.Schema);
        differences.ShouldContain($"unexpected schema \"{SchemaLeavingMigration.Schema}\"", StringComparison.Ordinal);
        differences.ShouldNotContain("table", StringComparison.Ordinal);
    }
}
