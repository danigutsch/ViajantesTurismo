using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain;
using SharedKernel.ContentRights;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>EF Core mapping for reviewed photo credits, one per image.</summary>
internal sealed class ContentCreditConfiguration : IEntityTypeConfiguration<ContentCredit>
{
    /// <summary>The table holding the reviewed credit of each image.</summary>
    public const string TableName = "PhotoCredits";

    /// <summary>Maps the credit table, its column limits and enum conversions.</summary>
    public void Configure(EntityTypeBuilder<ContentCredit> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(credit => credit.SubjectId).HasUniqueRule(EfContentCreditStore.ImageRule);
        entity.Property(credit => credit.SubjectId).ValueGeneratedNever();
        entity.Property(credit => credit.Version).IsRecordVersion();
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
