using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Configures the travel documents that belong to a document lineage.</summary>
internal sealed class TravelDocumentConfiguration : IEntityTypeConfiguration<TravelDocument>
{
    /// <summary>Maps the document, its source, the unique booking/type and tour/type indexes and its revisions.</summary>
    public void Configure(EntityTypeBuilder<TravelDocument> entity)
    {
        entity.ToTable(TravelDocumentSchema.DocumentsTable, table => table.HasCheckConstraint(
            TravelDocumentSchema.SourceConstraint,
            "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)"));
        entity.HasKey(document => document.Id);
        entity.Property(document => document.Id).ValueGeneratedNever();
        entity.BelongsToDocumentLineage(document => document.Id);
        entity.Property(document => document.BookingId);
        entity.Property(document => document.TourId);
        entity.Property(document => document.Type).HasConversion<string>().IsRequired();
        entity.Property(document => document.Audience).HasConversion<string>().IsRequired();
        entity.Ignore(document => document.Lineage);
        entity.Ignore(document => document.Version);
        entity.HasIndex(document => new { document.BookingId, document.Type })
            .IsUnique()
            .HasDatabaseName(TravelDocumentSchema.BookingUniqueIndex)
            .HasUniqueRule(TravelDocumentSchema.SourceUniqueRule);
        entity.HasIndex(document => new { document.TourId, document.Type })
            .IsUnique()
            .HasDatabaseName(TravelDocumentSchema.TourUniqueIndex)
            .HasUniqueRule(TravelDocumentSchema.SourceUniqueRule);
        entity.HasMany(document => document.Revisions)
            .WithOne()
            .HasForeignKey(revision => revision.DocumentId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired();
        entity.Navigation(document => document.Revisions).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
