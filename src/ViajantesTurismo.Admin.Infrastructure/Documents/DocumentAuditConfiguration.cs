using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Configures persistence for immutable document audit metadata.</summary>
internal sealed class DocumentAuditConfiguration : IEntityTypeConfiguration<DocumentAuditRecord>
{
    /// <summary>Maps document audit records, their enum conversions, length limits and retention index.</summary>
    public void Configure(EntityTypeBuilder<DocumentAuditRecord> entity)
    {
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.ActorId).HasMaxLength(DocumentAuditLimits.MaxActorIdLength).IsRequired();
        entity.Property(record => record.DocumentId);
        entity.Property(record => record.BookingId);
        entity.Property(record => record.TourId);
        entity.Property(record => record.DocumentRevision);
        entity.Property(record => record.Operation).HasConversion<string>().IsRequired();
        entity.Property(record => record.HoldId);
        entity.Property(record => record.HoldBasis).HasMaxLength(DocumentAuditLimits.MaxHoldBasisLength);
        entity.Property<Guid?>(DocumentAuditLineage.PropertyName);
        entity.HasIndex(DocumentAuditLineage.PropertyName);
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_DocumentAuditRecords_DocumentLineageStamped",
            $"\"{nameof(DocumentAuditRecord.DocumentId)}\" IS NULL OR \"{DocumentAuditLineage.PropertyName}\" IS NOT NULL"));
        entity.Property(record => record.Outcome).HasConversion<string>().IsRequired();
        entity.Property(record => record.ReasonCode).HasConversion<string>().IsRequired();
        entity.Property(record => record.CorrelationId).HasMaxLength(DocumentAuditLimits.MaxCorrelationIdLength).IsRequired();
        entity.Property(record => record.OccurredAtUtc).IsRequired();
        entity.Property(record => record.RetentionExpiresAt).IsRequired();
        entity.HasIndex(record => record.RetentionExpiresAt)
            .HasDatabaseName("IX_DocumentAuditRecords_RetentionExpiresAt");
    }
}
