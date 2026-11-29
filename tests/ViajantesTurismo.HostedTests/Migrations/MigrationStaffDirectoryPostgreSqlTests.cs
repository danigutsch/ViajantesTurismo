using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed staff directory expansion against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationStaffDirectoryPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Predecessor = "20261126125354_AddAdminWorkflowCorrelation";
    private const string Target = "20261128173242_AddStaffDirectory";
    private const string Asset = "admin-staff-directory";

    [Fact]
    public async Task Governed_staff_directory_expansion_matches_EF_and_rejects_a_non_unique_subject_index()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteAdminExpansionManifest(scope, Asset, ct);
        var drift = await MigrationBaselineFixture.WriteAdminVerificationManifest(scope, Asset, ct);
        await using var expected = await fixture.CreateDatabase(ct);
        await scope.Provision(ct);
        await using var predecessor = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", expected.ConnectionString);
        await predecessor.GetService<IMigrator>().MigrateAsync(Predecessor, ct);
        await ef.GetService<IMigrator>().MigrateAsync(Predecessor, ct);
        var originalShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var expectedPredecessorShape = await MigrationBaselineSchema.Read(expected.ConnectionString, ct);
        await ef.GetService<IMigrator>().MigrateAsync(Target, ct);
        await scope.GrantAdminExpansion([], [], createsSchema: true, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);

        // Assert
        expansionError.ShouldBe(string.Empty);
        expansionCode.ShouldBe(0);
        retryError.ShouldBe(string.Empty);
        retryCode.ShouldBe(0);
        retryOutput.ShouldContain("expand 1 already completed", StringComparison.Ordinal);
        retryOutput.ShouldContain("verify 2 already completed", StringComparison.Ordinal);
        originalShape.ShouldBe(expectedPredecessorShape);
        expandedShape.ShouldNotBe(originalShape);
        retriedShape.ShouldBe(expandedShape);
        retriedShape.ShouldBe(await MigrationBaselineSchema.Read(expected.ConnectionString, ct));
        (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray().ShouldBe(
            (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray());

        // A fresh manifest reruns verification after the subject index loses its uniqueness.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            DROP INDEX staff."IX_members_SubjectId";
            CREATE INDEX "IX_members_SubjectId" ON staff.members ("SubjectId");
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_staff_directory_rollback_restores_the_predecessor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(Predecessor, ct);
        var before = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var schemasBefore = await MigrationBaselineSchema.ReadSchemas(database.ConnectionString, ct);
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(Target, ct);
        var expanded = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        await migrator.MigrateAsync(Predecessor, ct);
        var contracted = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var schemasAfter = await MigrationBaselineSchema.ReadSchemas(database.ConnectionString, ct);

        // Assert
        schemasBefore.ShouldNotContain("staff");
        expanded.ShouldNotBe(before);
        contracted.ShouldBe(before);
        schemasAfter.ShouldBe(schemasBefore);
        (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray().ShouldBe(history);
    }
}
