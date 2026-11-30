using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Configures document lineage aggregate persistence.</summary>
internal sealed class DocumentLineageConfiguration : IEntityTypeConfiguration<DocumentLineage>
{
    /// <summary>Maps the lineage keys, concurrency token, unique booking/type and tour/type indexes and revisions relationship.</summary>
    public void Configure(EntityTypeBuilder<DocumentLineage> entity)
    {
        entity.HasKey(lineage => lineage.Id);
        entity.Property(lineage => lineage.Id).ValueGeneratedNever();
        entity.Property(lineage => lineage.BookingId);
        entity.Property(lineage => lineage.TourId);
        entity.ToTable(table => table.HasCheckConstraint(
            DocumentDraftSchema.LineageSourceConstraint,
            "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)"));
        entity.Property(lineage => lineage.Type).HasConversion<string>().IsRequired();
        entity.Property(lineage => lineage.Audience).HasConversion<string>().IsRequired();
        entity.Property(lineage => lineage.HighestRevision).IsRequired();
        entity.Property(lineage => lineage.HighestFinalizedRevision).IsRequired();
        entity.Property(lineage => lineage.RegenerationRequiredRevisionId);
        entity.Property(lineage => lineage.Version).IsConcurrencyToken().IsRequired();
        entity.HasIndex(lineage => new { lineage.BookingId, lineage.Type })
            .IsUnique()
            .HasDatabaseName(DocumentDraftSchema.LineageUniqueIndex)
            .HasUniqueRule(DocumentDraftSchema.RevisionUniqueRule);
        entity.HasIndex(lineage => new { lineage.TourId, lineage.Type })
            .IsUnique()
            .HasDatabaseName(DocumentDraftSchema.TourLineageUniqueIndex)
            .HasUniqueRule(DocumentDraftSchema.RevisionUniqueRule);
        entity.HasMany(lineage => lineage.Revisions)
            .WithOne()
            .HasForeignKey(document => document.DocumentLineageId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
        entity.Navigation(lineage => lineage.Revisions).Metadata.SetField("_revisions");
        entity.Navigation(lineage => lineage.Revisions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
