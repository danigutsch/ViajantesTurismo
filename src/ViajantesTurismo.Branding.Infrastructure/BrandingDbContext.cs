using Microsoft.EntityFrameworkCore;
using SharedKernel.Branding.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;

namespace ViajantesTurismo.Branding.Infrastructure;

/// <summary>
/// EF Core context for Branding persisted models. The settings, revision, logo and recovery audit model comes from
/// <see cref="BrandingStoreOptions"/> through the <see cref="IDbContextConfiguration{TContext}"/> parts.
/// </summary>
public sealed class BrandingDbContext(
    DbContextOptions<BrandingDbContext> options,
    IEnumerable<IDbContextConfiguration<BrandingDbContext>>? configurations = null) : DbContext(options)
{
    /// <summary>Database schema that holds Branding tables.</summary>
    internal const string SchemaName = BrandingStoreOptions.DefaultSchema;
    /// <summary>Schema that holds the EF migrations history table.</summary>
    internal const string MigrationsHistorySchemaName = "public";

    /// <inheritdoc />
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        if (configurations is not null)
        {
            foreach (var configuration in configurations)
            {
                configuration.ConfigureConventions(configurationBuilder);
            }
        }
    }

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema(SchemaName);

        if (configurations is not null)
        {
            foreach (var configuration in configurations)
            {
                configuration.ConfigureModel(modelBuilder);
            }
        }
    }
}
