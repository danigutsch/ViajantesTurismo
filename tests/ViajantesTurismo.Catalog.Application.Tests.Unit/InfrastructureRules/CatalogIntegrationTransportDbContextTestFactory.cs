using Microsoft.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Creates transport contexts over a private in-memory database.</summary>
internal static class CatalogIntegrationTransportDbContextTestFactory
{
    /// <summary>Creates a transport context with the given contributed configurations, or none.</summary>
    public static CatalogIntegrationTransportDbContext Create(
        IEnumerable<IDbContextConfiguration<CatalogIntegrationTransportDbContext>>? configurations)
    {
        var options = new DbContextOptionsBuilder<CatalogIntegrationTransportDbContext>()
            .UseInMemoryDatabase(Guid.CreateVersion7().ToString("N"))
            .EnableServiceProviderCaching(false)
            .Options;
        return new CatalogIntegrationTransportDbContext(options, configurations);
    }
}
