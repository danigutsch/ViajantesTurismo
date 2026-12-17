using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.DocumentWorkflow.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Configures the travel facts of document revisions.</summary>
internal sealed class TravelDocumentRevisionConfiguration : IEntityTypeConfiguration<TravelDocumentRevision>
{
    /// <summary>Maps the travelers, the branding revision, and the review flags of a revision.</summary>
    public void Configure(EntityTypeBuilder<TravelDocumentRevision> entity)
    {
        entity.ToTable(TravelDocumentSchema.RevisionsTable);
        entity.HasKey(revision => revision.Id);
        entity.Property(revision => revision.Id).ValueGeneratedNever();
        entity.BelongsToDocumentRevision(revision => revision.Id);
        entity.PrimitiveCollection(revision => revision.TravelerCustomerIds).IsRequired();
        entity.Property(revision => revision.BrandingSourceRevision).IsRequired();
        entity.Property(revision => revision.RequiresManualReview).IsRequired();
        entity.Property(revision => revision.ManualReviewReasons)
            .HasConversion<string>()
            .HasMaxLength(DocumentLimits.MaxManualReviewReasonsLength)
            .IsRequired();
    }
}
