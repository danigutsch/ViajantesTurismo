using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed Gallery operations access audit expansion against the exact Catalog EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationGalleryOperationsAccessAuditPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Context = "catalog";
    private const string MigrationName = "AddGalleryOperationsAccessAudit";
    private const string Asset = "catalog-gallery-access-audit";

    [Fact]
    public async Task Governed_Gallery_access_audit_expansion_matches_EF_and_rejects_a_reordered_workflow_index()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        var manifest = await MigrationBaselineFixture.WriteCatalogExpansionManifest(scope, Asset, ct);
        var drift = await MigrationBaselineFixture.WriteCatalogVerificationManifest(scope, Asset, ct);
        await using var expected = await fixture.CreateDatabase(ct);
        await scope.Provision(ct);
        await using var predecessor = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, expected.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        await predecessor.GetService<IMigrator>().MigrateAsync(previous, ct);
        await ef.GetService<IMigrator>().MigrateAsync(previous, ct);
        var originalShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var expectedPredecessorShape = await MigrationBaselineSchema.Read(expected.ConnectionString, ct);
        await ef.GetService<IMigrator>().MigrateAsync(target, ct);
        await scope.GrantCatalogSchemaExpansion(ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var expandedSchemas = await MigrationBaselineSchema.ReadSchemas(database.ConnectionString, ct);
        var expectedSchemas = await MigrationBaselineSchema.ReadSchemas(expected.ConnectionString, ct);
        var history = (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var expectedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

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
        expandedSchemas.ShouldBe(expectedSchemas);
        expandedSchemas.ShouldContain("operations");
        history.ShouldBe(expectedHistory);
        history.Last().ShouldBe(target);

        // A fresh manifest reruns verification after the workflow index keeps its name but loses its column order.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            DROP INDEX operations."IX_gallery_access_audit_WorkflowCorrelationId_OccurredAtUtc";
            CREATE INDEX "IX_gallery_access_audit_WorkflowCorrelationId_OccurredAtUtc"
                ON operations.gallery_access_audit ("OccurredAtUtc", "WorkflowCorrelationId");
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_Gallery_access_audit_rollback_restores_the_predecessor_schema_and_history()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext(Context, database.ConnectionString);
        var (previous, target) = MigrationBaselineFixture.FindMigration(ef, MigrationName);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(previous, ct);
        var before = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var schemasBefore = await MigrationBaselineSchema.ReadSchemas(database.ConnectionString, ct);
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(target, ct);
        var expanded = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        await migrator.MigrateAsync(previous, ct);
        var contracted = await MigrationBaselineSchema.Read(database.ConnectionString, ct);
        var schemasAfter = await MigrationBaselineSchema.ReadSchemas(database.ConnectionString, ct);
        var contractedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Assert
        schemasBefore.ShouldNotContain("operations");
        expanded.ShouldNotBe(before);
        contracted.ShouldBe(before);
        schemasAfter.ShouldBe(schemasBefore);
        contractedHistory.ShouldBe(history);
    }
}
