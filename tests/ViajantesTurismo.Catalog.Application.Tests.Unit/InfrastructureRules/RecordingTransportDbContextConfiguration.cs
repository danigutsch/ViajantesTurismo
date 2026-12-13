using Microsoft.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.InfrastructureRules;

/// <summary>Records which model-building hooks the transport context forwarded and maps one marker entity.</summary>
internal sealed class RecordingTransportDbContextConfiguration : IDbContextConfiguration<CatalogIntegrationTransportDbContext>
{
    /// <summary>Gets whether the conventions hook ran.</summary>
    public bool ConfiguredConventions
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) => ConfiguredConventions = true;

    /// <inheritdoc />
    public void ConfigureOptions(DbContextOptionsBuilder optionsBuilder)
    {
    }

    /// <inheritdoc />
    public void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<TransportMarkerEntity>().HasKey(marker => marker.Id);
}
