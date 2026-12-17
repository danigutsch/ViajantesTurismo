using Npgsql;
using SharedKernel.EventSourcing.Npgsql;
using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Schema;

/// <summary>Verifies the provider-owned Catalog schema objects that the Catalog migrations create.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class CatalogMigrationSchemaPostgreSqlTests(HostedTestFixture shared)
{
    [Fact]
    public async Task Migrations_alone_create_both_valid_gallery_status_indexes()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await shared.Databases.Create(ct);
        await using var dataSource = NpgsqlDataSource.Create(database.ConnectionString);

        // Act
        await CatalogSchemaPostgreSqlScenario.Migrate(database.ConnectionString, ct);
        var valid = await CatalogGalleryProcessStatusIndexFixture.CountValidIndexes(dataSource, ct);

        // Assert
        valid.ShouldBe(2);
    }

    [Fact]
    public async Task Migrations_create_the_event_store_that_the_provider_schema_leaves_unchanged()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var migrated = await shared.Databases.Create(ct);
        await using var providerSource = NpgsqlDataSource.Create(migrated.ConnectionString);
        string[] galleryIndexes = [.. CatalogGalleryProcessStatusIndexFixture.IndexNames];

        // Act
        await CatalogSchemaPostgreSqlScenario.Migrate(migrated.ConnectionString, ct);
        var fromMigrations = await CatalogSchemaPostgreSqlScenario.DescribeEventStore(migrated.ConnectionString, galleryIndexes, ct);
        await using var provider = providerSource.CreateCommand(PostgreSqlEventSourcingSchema.CreateSchemaSql(options: null));
        await provider.ExecuteNonQueryAsync(ct);
        var fromProvider = await CatalogSchemaPostgreSqlScenario.DescribeEventStore(migrated.ConnectionString, galleryIndexes, ct);

        // Assert
        fromProvider.ShouldNotBeEmpty();
        fromMigrations.ShouldBe(fromProvider);
    }
}
