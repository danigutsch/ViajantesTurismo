using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Maps the append-only completeness watermarks of the disposition history.</summary>
internal sealed class DocumentDispositionWatermarkConfiguration : IEntityTypeConfiguration<DocumentDispositionWatermark>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DocumentDispositionWatermark> entity)
    {
        entity.ToTable(DispositionHistorySchema.WatermarksTable, DispositionHistorySchema.Name);
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.CompleteThrough).IsRequired();
        entity.Property(record => record.RecordedBy).HasMaxLength(DocumentDispositionLimits.MaxCodeLength).IsRequired();
        entity.Property(record => record.RecordedAt).IsRequired();
        entity.HasIndex(record => record.CompleteThrough);
    }
}
