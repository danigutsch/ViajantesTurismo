using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>EF Core mapping for the catalog tour read model.</summary>
internal sealed class CatalogTourReadModelEntityConfiguration : IEntityTypeConfiguration<CatalogTourReadModelEntity>
{
    /// <summary>The projected Catalog tour table.</summary>
    internal const string TableName = "CatalogTourReadModels";

    /// <summary>The rule that one Admin tour has one Catalog tour.</summary>
    private const string AdminTourRule = "catalog.admin-tour";

    /// <summary>Maps the table, indexes, column limits and concurrency tokens.</summary>
    public void Configure(EntityTypeBuilder<CatalogTourReadModelEntity> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(tour => tour.CatalogTourId);
        entity.Property(tour => tour.CatalogTourId).ValueGeneratedNever();
        entity.HasIndex(tour => tour.AdminTourId).IsUnique().HasUniqueRule(AdminTourRule);
        // WHY: The committed streams decide who has a slug. Rows can share one while a projection is behind.
        entity.HasIndex(tour => tour.Slug);

        entity.Property(tour => tour.Identifier).HasMaxLength(CatalogDomainLimits.MaxDefaultLength).IsRequired();
        entity.Property(tour => tour.Title).HasMaxLength(CatalogDomainLimits.MaxNameLength).IsRequired();
        entity.Property(tour => tour.Slug).HasMaxLength(CatalogDomainLimits.MaxSlugLength).IsRequired();
        entity.Property(tour => tour.Summary).HasMaxLength(CatalogDomainLimits.MaxBodyLength).IsRequired();
        entity.Property(tour => tour.Description).HasMaxLength(CatalogDomainLimits.MaxBodyLength).IsRequired();
        entity.Property(tour => tour.Itinerary).HasMaxLength(CatalogDomainLimits.MaxBodyLength).IsRequired();
        entity.Property(tour => tour.SeoTitle).HasMaxLength(CatalogDomainLimits.MaxNameLength).IsRequired();
        entity.Property(tour => tour.SeoDescription).HasMaxLength(CatalogDomainLimits.MaxBodyLength).IsRequired();
        entity.Property(tour => tour.StreamVersion).HasDefaultValue(1L).IsRequired();
        entity.Property(tour => tour.PresentationPosition).IsRequired().IsConcurrencyToken();
        entity.Property(tour => tour.GalleryPosition).IsRequired().IsConcurrencyToken();
        entity.Property(tour => tour.PublicationPosition).IsRequired().IsConcurrencyToken();
        entity.Property(tour => tour.Position).IsConcurrencyToken();
        entity.Property(tour => tour.UpdatedAt).IsRequired();
    }
}
