using Microsoft.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Media;
using ViajantesTurismo.Catalog.Infrastructure.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure;

/// <summary>
/// EF Core context for Catalog persisted models.
/// </summary>
public sealed class CatalogDbContext(
    DbContextOptions<CatalogDbContext> options,
    IEnumerable<IDbContextConfiguration<CatalogDbContext>>? configurations = null) : DbContext(options)
{
    /// <summary>
    /// Gets editable public content entries.
    /// </summary>
    public DbSet<EditablePublicContent> PublicContent => Set<EditablePublicContent>();

    /// <summary>Gets the Catalog tour read model rows.</summary>
    internal DbSet<CatalogTourReadModelEntity> CatalogTourReadModels => Set<CatalogTourReadModelEntity>();

    /// <summary>Gets durable Catalog tour retirement markers.</summary>
    internal DbSet<CatalogTourRetirementEntity> CatalogTourRetirements => Set<CatalogTourRetirementEntity>();

    /// <summary>Gets the public media images with their variants, tour links and accessibility texts.</summary>
    internal DbSet<PublicMediaImage> PublicMediaImages => Set<PublicMediaImage>();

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

        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.ApplyConfiguration(new EditablePublicContentConfiguration());
        modelBuilder.ApplyConfiguration(new CatalogTourReadModelEntityConfiguration());
        modelBuilder.Entity<CatalogGalleryPlacementIntentEntity>(intent =>
        {
            intent.ToTable(CatalogGalleryPlacementIntentEntity.TableName);
            intent.HasKey(row => row.Id);
            intent.Property(row => row.Id).ValueGeneratedNever();
            intent.HasIndex(row => new { row.CatalogTourId, row.Sequence }).IsUnique();
        });
        modelBuilder.Entity<CatalogTourRetirementEntity>(retirement =>
        {
            retirement.ToTable(CatalogTourRetirementEntity.TableName);
            retirement.HasKey(row => row.AdminTourId);
            retirement.Property(row => row.AdminTourId).ValueGeneratedNever();
        });
        modelBuilder.ApplyConfiguration(new PublicMediaImageConfiguration());
        modelBuilder.ApplyConfiguration(new GalleryOperationsAccessAuditConfiguration());
        if (configurations is not null)
        {
            foreach (var configuration in configurations)
            {
                configuration.ConfigureModel(modelBuilder);
            }
        }
    }
}
