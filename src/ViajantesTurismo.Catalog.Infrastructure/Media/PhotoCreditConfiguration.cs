using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>EF Core mapping for reviewed photo credits, one per image.</summary>
internal sealed class PhotoCreditConfiguration : IEntityTypeConfiguration<PhotoCredit>
{
    /// <summary>The table holding the reviewed credit of each image.</summary>
    public const string TableName = "PhotoCredits";

    /// <summary>Maps the credit table, its column limits and enum conversions.</summary>
    public void Configure(EntityTypeBuilder<PhotoCredit> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(credit => credit.ImageId).HasUniqueRule(EfPhotoCreditStore.ImageRule);
        entity.Property(credit => credit.ImageId).ValueGeneratedNever();
        entity.Property(credit => credit.Version).IsConcurrencyToken();
        entity.Property(credit => credit.CreatorName).HasMaxLength(CatalogDomainLimits.MaxPhotoCreditTextLength).IsRequired();
        entity.Property(credit => credit.CreatorKind).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(credit => credit.WorkTitle).HasMaxLength(CatalogDomainLimits.MaxPhotoCreditTextLength);
        entity.Property(credit => credit.SourceUrl)
            .HasConversion(url => url!.Value, value => WebUrl.Restore(value))
            .HasMaxLength(CatalogDomainLimits.MaxPhotoCreditUrlLength);
        entity.Property(credit => credit.License).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(credit => credit.LicenseTermsUrl)
            .HasConversion(url => url!.Value, value => WebUrl.Restore(value))
            .HasMaxLength(CatalogDomainLimits.MaxPhotoCreditUrlLength);
        entity.Property(credit => credit.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.HasIndex(credit => credit.Status);
        entity.Ignore(credit => credit.Fields);
        entity.Ignore(credit => credit.IsPublished);
    }
}
