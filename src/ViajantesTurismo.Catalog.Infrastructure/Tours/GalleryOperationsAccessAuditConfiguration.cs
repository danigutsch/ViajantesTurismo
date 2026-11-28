using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Maps the private, append-only audit for Gallery operations reads.</summary>
internal sealed class GalleryOperationsAccessAuditConfiguration : IEntityTypeConfiguration<GalleryOperationsAccessAuditEntity>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<GalleryOperationsAccessAuditEntity> entity)
    {
        entity.ToTable(GalleryOperationsAccessAuditEntity.TableName, GalleryOperationsAccessAuditEntity.Schema);
        entity.HasKey(audit => audit.Id);
        entity.Property(audit => audit.Id).ValueGeneratedNever();
        entity.Property(audit => audit.Access).HasConversion<string>().HasMaxLength(64).IsRequired();
        entity.Property(audit => audit.ActorId).HasMaxLength(GalleryOperationsAccessAuditEntity.MaxActorIdLength).IsRequired();
        entity.Property(audit => audit.OccurredAtUtc).IsRequired();
        entity.HasIndex(audit => new { audit.WorkflowCorrelationId, audit.OccurredAtUtc });
    }
}
