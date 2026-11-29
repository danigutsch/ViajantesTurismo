using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses the governed tour-scoped document expansion against the exact Admin EF history.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationTourScopedDocumentsPostgreSqlTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    private const string Predecessor = "20261128192043_AddBrandingRecoveryActions";
    private const string Target = "20261128213641_AddTourScopedDocuments";
    private const string Asset = "admin-tour-scoped-documents";
    private const string EligibilityFunction = "EnforceDocumentDraftBookingEligibility";

    [Fact]
    public async Task Governed_tour_scoped_document_expansion_matches_EF_and_rejects_an_unvalidated_source_check()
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
        var originalShape = await MigrationBaselineFixture.Capture(database, ct);
        var expectedPredecessorShape = await MigrationBaselineFixture.Capture(expected, ct);
        await ef.GetService<IMigrator>().MigrateAsync(Target, ct);
        await scope.GrantAdminExpansion(
            ["public"],
            [("public", "DocumentLineages"), ("public", "DocumentDrafts"), ("public", "DocumentAuditRecords")],
            createsSchema: false,
            ct);
        await scope.GrantAdminFunctionOwnership("public", EligibilityFunction, ct);

        // Act
        var (expansionCode, _, expansionError) = await scope.Run(manifest, ct);
        var expandedShape = await MigrationBaselineFixture.Capture(database, ct);
        var (retryCode, retryOutput, retryError) = await scope.Run(manifest, ct);
        var retriedShape = await MigrationBaselineFixture.Capture(database, ct);

        // Assert
        expansionError.ShouldBe(string.Empty);
        expansionCode.ShouldBe(0);
        retryError.ShouldBe(string.Empty);
        retryCode.ShouldBe(0);
        retryOutput.ShouldContain("expand 1 already completed", StringComparison.Ordinal);
        retryOutput.ShouldContain("verify 2 already completed", StringComparison.Ordinal);
        originalShape.DescribeDifferences(expectedPredecessorShape).ShouldBe(string.Empty);
        expandedShape.ShouldNotBe(originalShape);
        retriedShape.DescribeDifferences(expandedShape).ShouldBe(string.Empty);
        retriedShape.DescribeDifferences(await MigrationBaselineFixture.Capture(expected, ct)).ShouldBe(string.Empty);
        (await predecessor.Database.GetAppliedMigrationsAsync(ct)).ToArray().ShouldBe(
            (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray());
        (await predecessor.Database.GetAppliedMigrationsAsync(ct)).Last().ShouldBe(Target);

        // A fresh manifest reruns verification after the draft source check stops being validated.
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await using var replace = new NpgsqlCommand("""
            ALTER TABLE public."DocumentDrafts" DROP CONSTRAINT "CK_DocumentDrafts_BookingOrTour";
            ALTER TABLE public."DocumentDrafts" ADD CONSTRAINT "CK_DocumentDrafts_BookingOrTour"
                CHECK (("BookingId" IS NULL) <> ("TourId" IS NULL)) NOT VALID;
            """, owner);
        await replace.ExecuteNonQueryAsync(ct);
        var (driftCode, _, driftError) = await scope.Run(drift, ct);
        driftCode.ShouldBe(1);
        driftError.ShouldContain("verify 1 failed", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_EF_tour_scoped_document_rollback_restores_the_predecessor_when_no_tour_document_exists()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var ef = MigrationBaselineFixture.CreateContext("admin", database.ConnectionString);
        var migrator = ef.GetService<IMigrator>();
        await migrator.MigrateAsync(Predecessor, ct);
        var before = await MigrationBaselineFixture.Capture(database, ct);
        var history = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();

        // Act
        await migrator.MigrateAsync(Target, ct);
        var expanded = await MigrationBaselineFixture.Capture(database, ct);
        var tourDocuments = await CountTourDocuments(database.ConnectionString, ct);
        await migrator.MigrateAsync(Predecessor, ct);
        var contracted = await MigrationBaselineFixture.Capture(database, ct);

        // Assert
        expanded.ShouldNotBe(before);
        tourDocuments.ShouldBe(0L);
        contracted.DescribeDifferences(before).ShouldBe(string.Empty);
        (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray().ShouldBe(history);
    }

    private static async Task<long> CountTourDocuments(string connectionString, CancellationToken ct)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var count = new NpgsqlCommand("""
            SELECT (SELECT count(*) FROM public."DocumentLineages" WHERE "TourId" IS NOT NULL)
                 + (SELECT count(*) FROM public."DocumentDrafts" WHERE "TourId" IS NOT NULL)
                 + (SELECT count(*) FROM public."DocumentAuditRecords" WHERE "TourId" IS NOT NULL);
            """, connection);
        return (long)(await count.ExecuteScalarAsync(ct))!;
    }
}
