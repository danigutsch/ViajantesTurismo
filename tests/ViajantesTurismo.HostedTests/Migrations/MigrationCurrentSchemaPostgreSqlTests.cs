using Microsoft.EntityFrameworkCore;
using Npgsql;
using SharedKernel.EventSourcing.Npgsql;
using SharedKernel.Testing;

namespace ViajantesTurismo.HostedTests.Migrations;

/// <summary>Rehearses governed Admin and Catalog forward sequences from the reviewed baseline.</summary>
[TestScope(TestScope.Integration)]
public sealed class MigrationCurrentSchemaPostgreSqlTests(PostgreSqlTestServerFixture fixture, ITestOutputHelper output)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Catalog_forward_expansion_keeps_the_historical_tour_readable_to_the_runtime()
    {
        // Arrange
        const string context = "catalog";
        const string journal = "governed_migration_catalog";
        var ct = TestContext.Current.CancellationToken;
        await using var scope = new MigrationExecutionPostgreSqlScenario(await fixture.CreateDatabase(ct));
        await scope.Provision(ct);
        await scope.GrantBaselineCreation(asBranding: false, ct);
        await scope.ProvisionSharedBranding(ct);
        await scope.ProvisionCatalogEventStoreSchema(ct);
        var baseline = await MigrationBaselineFixture.WriteManifest(scope, context, ct, journal);
        var initialized = await scope.Run(baseline, ct);
        initialized.Error.ShouldBe(string.Empty);
        initialized.ExitCode.ShouldBe(0);
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await MigrationBaselineFixture.SeedPredecessor(context, owner, ct);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: false, ct);
        await scope.ProvisionCatalogTourRuntime(ct);
        await using var runtime = await scope.OpenRuntime(ct);
        await using var predecessorProjection = new NpgsqlCommand("""
            SELECT "Title"
            FROM public."CatalogTourReadModels"
            WHERE "CatalogTourId" = '51c40197-bb22-41f1-b68f-646ef84a9892'
              AND "AdminTourId" = 'b99ec6e2-7a59-435f-8536-8e3d5ea2caf8'
              AND "Identifier" = 'fixture-tour' AND "Slug" = 'fixture-tour' AND "IsPublished";
            """, runtime);
        var predecessorTitle = await predecessorProjection.ExecuteScalarAsync(ct) as string;
        var manifests = await MigrationBaselineFixture.WriteForwardManifests(scope, context, journal, ct);
        await using var ddl = new NpgsqlCommand("CREATE TABLE public.rollout_runtime_must_not_create (id integer);", runtime);
        await using var tempDdl = new NpgsqlCommand("CREATE TEMP TABLE rollout_runtime_must_not_create (id integer);", runtime);
        Func<Task> createTable = () => ddl.ExecuteNonQueryAsync(ct);
        Func<Task> createTemporaryTable = () => tempDdl.ExecuteNonQueryAsync(ct);

        // Act
        foreach (var manifest in manifests)
        {
            if (manifest.Asset == MigrationBaselineFixture.CatalogOperationsSchema)
            {
                await MigrationBaselineFixture.SeedCatalogOperationsPredecessor(owner, ct);
            }

            var applied = await scope.Run(manifest.Path, ct);
            applied.Error.ShouldBe(string.Empty);
            applied.ExitCode.ShouldBe(0);
        }

        var expandedTitle = await predecessorProjection.ExecuteScalarAsync(ct) as string;
        await using var reader = new CatalogMigrationRehearsalReader(scope.RuntimeConnectionString);
        var tour = await reader.ReadPublishedTour("fixture-tour", ct);
        var deniedTable = await createTable.ShouldThrow<PostgresException>();
        var deniedTemporaryTable = await createTemporaryTable.ShouldThrow<PostgresException>();

        // Assert
        predecessorTitle.ShouldBe("Passeio histórico");
        expandedTitle.ShouldBe(predecessorTitle);
        tour.CatalogTourId.ShouldBe(Guid.Parse("51c40197-bb22-41f1-b68f-646ef84a9892"));
        tour.AdminTourId.ShouldBe(Guid.Parse("b99ec6e2-7a59-435f-8536-8e3d5ea2caf8"));
        tour.Identifier.ShouldBe("fixture-tour");
        tour.Title.ShouldBe(predecessorTitle);
        tour.Slug.ShouldBe("fixture-tour");
        tour.IsPublished.ShouldBeTrue();
        tour.GalleryCoverId.ShouldBeNull();
        tour.GalleryPhotoIds.ShouldBeNull();
        tour.GalleryPosition.ShouldBe(0L);
        deniedTable.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
        deniedTemporaryTable.SqlState.ShouldBe(PostgresErrorCodes.InsufficientPrivilege);
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("catalog")]
    public async Task Governed_forward_sequence_preserves_reviewed_rows_and_matches_EF(string context)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var expected = await fixture.CreateDatabase(ct);
        var database = await fixture.CreateDatabase(ct);
        await using var scope = new MigrationExecutionPostgreSqlScenario(database);
        await scope.Provision(ct);
        await scope.GrantBaselineCreation(asBranding: false, ct);
        var journal = context == "catalog" ? "governed_migration_catalog" : string.Empty;
        if (context == "catalog")
        {
            await scope.ProvisionSharedBranding(ct);
            await scope.ProvisionCatalogEventStoreSchema(ct);
        }

        await using var ef = MigrationBaselineFixture.CreateContext(context, expected.ConnectionString);
        await ef.Database.MigrateAsync(ct);
        var expectedHistory = (await ef.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        if (context == "catalog")
        {
            await using var eventStore = NpgsqlDataSource.Create(expected.ConnectionString);
            await PostgreSqlEventSourcingSchema.Initialize(eventStore, options: null, ct);
        }

        var expectedShape = await MigrationBaselineFixture.Capture(expected, ct);
        var baseline = await MigrationBaselineFixture.WriteManifest(scope, context, ct, journal);
        var initialized = await scope.Run(baseline, ct);
        initialized.Error.ShouldBe(string.Empty);
        initialized.ExitCode.ShouldBe(0);
        await using var owner = await scope.OpenMigrationOwner(asBranding: false, ct);
        await MigrationBaselineFixture.SeedPredecessor(context, owner, ct);
        await scope.GrantWorkflowCorrelationExpansion(asBranding: false, ct);
        var manifests = await MigrationBaselineFixture.WriteForwardManifests(scope, context, journal, ct);

        // Act
        var outcomes = new List<(int ExitCode, string Error)>();
        foreach (var manifest in manifests)
        {
            if (manifest.Asset == MigrationBaselineFixture.CatalogOperationsSchema)
            {
                await MigrationBaselineFixture.SeedCatalogOperationsPredecessor(owner, ct);
            }

            var applied = await scope.Run(manifest.Path, ct);
            var repeated = await scope.Run(manifest.Path, ct);
            outcomes.Add((applied.ExitCode, applied.Error));
            outcomes.Add((repeated.ExitCode, repeated.Error));
        }

        await using var current = MigrationBaselineFixture.CreateContext(context, database.ConnectionString);
        var history = (await current.Database.GetAppliedMigrationsAsync(ct)).ToArray();
        var missingHistory = expectedHistory.Except(history, StringComparer.Ordinal).ToArray();
        var shape = await MigrationBaselineFixture.Capture(database, ct);

        var driftOutcomes = await MigrationBaselineFixture.ProbeCurrentSchemaVerifier(scope, context, journal, owner, ct);
        var operationsOutcomes = context == "catalog"
            ? await MigrationBaselineFixture.ProbeCatalogOperationsVerifier(scope, journal, owner, ct)
            : [];

        // Assert
        foreach (var outcome in outcomes)
        {
            outcome.Error.ShouldBe(string.Empty);
            outcome.ExitCode.ShouldBe(0);
        }

        missingHistory.ShouldBeEmpty();
        history.ShouldBe(expectedHistory);
        shape.DescribeDifferences(expectedShape).ShouldBe(string.Empty);
        (await MigrationBaselineFixture.ReadPredecessor(context, owner, ct)).ShouldBe(true);
        var driftCodes = driftOutcomes.Select(outcome => (outcome.Drift, outcome.ExitCode)).ToArray();
        (string Drift, int ExitCode)[] expectedDrift = context == "admin"
            ? [(MigrationBaselineFixture.UndriftedControl, 0), ("index-order", 1)]
            : [(MigrationBaselineFixture.UndriftedControl, 0), ("index-order", 1), ("primary-key", 1), ("position-default", 1), ("append-default", 1)];
        driftCodes.ShouldBe(expectedDrift);
        foreach (var outcome in driftOutcomes.Skip(1))
        {
            outcome.Error.ShouldContain("verify 1 failed", StringComparison.Ordinal);
        }

        await using var reader = await scope.OpenMigrationData(asBranding: false, ct);
        await using var runtimeProbe = new NpgsqlCommand("""
            SELECT public.unaccent('São Paulo') = 'Sao Paulo'
               AND NOT pg_catalog.has_database_privilege(current_database(), 'CREATE')
               AND NOT pg_catalog.has_schema_privilege('public', 'CREATE');
            """, reader);
        (await runtimeProbe.ExecuteScalarAsync(ct)).ShouldBe(true);

        if (context == "catalog")
        {
            (await MigrationBaselineFixture.ReadCatalogOperationsPredecessor(owner, ct)).ShouldBe(true);
            foreach (var (drift, exitCode, _) in operationsOutcomes)
            {
                output.WriteLine($"catalog-operations-verifier {drift} {exitCode}");
            }

            var failedVerification = "verify 1 failed (verification_failed)." + Environment.NewLine;
            (string Drift, int ExitCode, string Error)[] expectedOperations =
            [
                (MigrationBaselineFixture.UndriftedControl, 0, string.Empty),
                ("index-order", 1, failedVerification),
                ("deferrable-replacement", 1, failedVerification),
                ("deferrable-alternate", 1, failedVerification),
                ("deferrable-unrelated", 0, string.Empty)
            ];
            operationsOutcomes.ShouldBe(expectedOperations);
        }
    }
}
