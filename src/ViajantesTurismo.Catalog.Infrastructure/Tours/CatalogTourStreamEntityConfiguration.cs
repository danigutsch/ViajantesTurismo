using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>EF Core mapping for the committed state of the tour event streams.</summary>
internal sealed class CatalogTourStreamEntityConfiguration : IEntityTypeConfiguration<CatalogTourStreamEntity>
{
    /// <summary>The unique index that an event violates when it takes the public address of another tour.</summary>
    internal const string SlugIndexName = "IX_CatalogTourStreams_Slug";

    /// <summary>The rule that no two tours share a public address.</summary>
    private const string SlugRule = "catalog.tour-slug";

    /// <summary>Maps the table, its key, the unique public address and the publication token.</summary>
    public void Configure(EntityTypeBuilder<CatalogTourStreamEntity> entity)
    {
        entity.ToTable(CatalogTourStreamEntity.TableName);
        entity.HasKey(stream => stream.StreamId);
        entity.HasIndex(stream => stream.Slug).IsUnique().HasUniqueRule(SlugRule).HasDatabaseName(SlugIndexName);

        entity.Property(stream => stream.Slug).HasMaxLength(CatalogDomainLimits.MaxSlugLength).IsRequired();
        entity.Property(stream => stream.PublicationRevision).IsConcurrencyToken();
    }
}
