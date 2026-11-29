using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Infrastructure.Media;

/// <summary>EF Core mapping for the append-only photo credit audit records.</summary>
internal sealed class PhotoCreditAuditRecordConfiguration : IEntityTypeConfiguration<PhotoCreditAuditRecord>
{
    /// <summary>The table holding the photo credit audit records.</summary>
    public const string TableName = "PhotoCreditAuditRecords";

    /// <summary>Maps the audit table, keyed by record and indexed by image and time.</summary>
    public void Configure(EntityTypeBuilder<PhotoCreditAuditRecord> entity)
    {
        entity.ToTable(TableName);
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.ImageId).IsRequired();
        entity.Property(record => record.Operation).HasConversion<string>().HasMaxLength(32).IsRequired();
        entity.Property(record => record.ActorId).HasMaxLength(CatalogDomainLimits.MaxPhotoCreditActorIdLength).IsRequired();
        entity.Property(record => record.OccurredAt).IsRequired();
        entity.HasIndex(record => new { record.ImageId, record.OccurredAt, record.Id });
    }
}
