using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Branding.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Branding.Infrastructure;

/// <summary>Creates a <see cref="BrandingDbContext"/> for EF Core design-time tooling such as migrations.</summary>
internal sealed class BrandingDbContextDesignTimeFactory : IDesignTimeDbContextFactory<BrandingDbContext>
{
    /// <summary>Initializes a new instance of the <see cref="BrandingDbContextDesignTimeFactory"/> class.</summary>
    public BrandingDbContextDesignTimeFactory()
    {
    }

    /// <inheritdoc />
    public BrandingDbContext CreateDbContext(string[] args)
    {
        var services = new ServiceCollection();
        services.AddBrandingStore<BrandingDbContext>(BrandingDefaults.CreateStoreOptions());
        services.AddIntegrationEvents<BrandingDbContext>()
            .WithStorage(BrandingInfrastructureDependencyInjection.ConfigureBrandingIntegrationEventStorage)
            .WithOutbox()
            .WithTransportStorage();
        using var serviceProvider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<BrandingDbContext>()
            .UseNpgsql(
                Environment.GetEnvironmentVariable($"ConnectionStrings__{ResourceNames.CatalogDatabase}"),
                providerOptions => providerOptions.MigrationsHistoryTable(
                    "__EFMigrationsHistory_Branding",
                    schema: BrandingDbContext.MigrationsHistorySchemaName))
            .Options;

        return new BrandingDbContext(
            options,
            serviceProvider.GetServices<IDbContextConfiguration<BrandingDbContext>>());
    }
}
