using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain;

namespace ViajantesTurismo.Catalog.Infrastructure.PublicContent;

/// <summary>EF Core mapping for editable public content and its language variants.</summary>
internal sealed class EditablePublicContentConfiguration : IEntityTypeConfiguration<EditablePublicContent>
{
    /// <summary>Maps the content table, unique key, culture and enum conversions and owned variants.</summary>
    public void Configure(EntityTypeBuilder<EditablePublicContent> entity)
    {
        entity.ToTable("PublicContent");

        entity.HasKey(content => content.Id).HasUniqueRule(EfPublicContentStore.IdRule);
        entity.Property(content => content.Id).ValueGeneratedNever();
        entity.Property(content => content.Version).IsConcurrencyToken();

        entity.Ignore(content => content.Key);
        entity.HasIndex(content => content.ContentKey).IsUnique().HasDatabaseName("IX_PublicContent_Key")
            .HasUniqueRule(EfPublicContentStore.KeyRule);
        entity.Property(content => content.ContentKey)
            .HasConversion(key => key.Value, value => PublicContentKey.RequireCanonical(value))
            .HasColumnName("Key")
            .IsRequired()
            .HasMaxLength(CatalogDomainLimits.MaxDefaultLength);
        entity.Property(content => content.SourceLanguage)
            .HasConversion(culture => culture.Value, value => ContentCulture.Restore(value))
            .HasMaxLength(ContentCulture.MaxLength)
            .IsRequired();
        entity.Property(content => content.PublicationState).HasConversion<string>().IsRequired();

        entity.OwnsMany(content => content.Variants, variant =>
        {
            variant.ToTable("PublicContentVariants");
            variant.WithOwner().HasForeignKey("PublicContentId");
            variant.Property(v => v.Language)
                .HasConversion(culture => culture.Value, value => ContentCulture.Restore(value))
                .HasMaxLength(ContentCulture.MaxLength)
                .IsRequired();
            variant.Property(v => v.Title).HasMaxLength(CatalogDomainLimits.MaxNameLength).IsRequired();
            variant.Property(v => v.Body).HasMaxLength(CatalogDomainLimits.MaxBodyLength).IsRequired();
            variant.Property(v => v.SeoTitle).HasMaxLength(CatalogDomainLimits.MaxNameLength);
            variant.Property(v => v.MetaDescription).HasMaxLength(CatalogDomainLimits.MaxCaptionLength);
            variant.Property(v => v.ShareSummary).HasMaxLength(CatalogDomainLimits.MaxCaptionLength);
            variant.Property(v => v.RequiresHumanReview).IsRequired();
            variant.HasKey("PublicContentId", nameof(PublicContentVariant.Language));
        });

        entity.Navigation(content => content.Variants).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
