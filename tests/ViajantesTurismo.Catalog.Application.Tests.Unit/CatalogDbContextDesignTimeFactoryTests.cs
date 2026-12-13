using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

public sealed class CatalogDbContextDesignTimeFactoryTests
{
    [Fact]
    public void Design_time_factory_configures_catalog_postgresql_provider_without_a_default_database()
    {
        // Arrange
        var factory = new CatalogDbContextDesignTimeFactory();

        // Act
        using var dbContext = factory.CreateDbContext([]);
        var providerName = dbContext.Database.ProviderName;
        var connectionString = dbContext.Database.GetDbConnection().ConnectionString;

        // Assert
        providerName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        connectionString.ShouldBe(string.Empty);
    }
}
