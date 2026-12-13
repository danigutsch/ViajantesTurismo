using Microsoft.EntityFrameworkCore;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure;

[TestScope(TestScope.Integration)]
public sealed class AdminWriteDbContextDesignTimeFactoryTests
{
    [Fact]
    public void Design_time_factory_configures_admin_postgresql_provider_without_a_default_database()
    {
        // Arrange
        var factory = new AdminWriteDbContextDesignTimeFactory();

        // Act
        using var dbContext = factory.CreateDbContext([]);
        var providerName = dbContext.Database.ProviderName;
        var connectionString = dbContext.Database.GetDbConnection().ConnectionString;

        // Assert
        providerName.ShouldBe("Npgsql.EntityFrameworkCore.PostgreSQL");
        connectionString.ShouldBe(string.Empty);
    }
}
