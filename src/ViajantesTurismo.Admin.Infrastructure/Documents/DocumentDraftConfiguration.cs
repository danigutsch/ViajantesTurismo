using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>
/// Configures persistence for generated document revisions and their classified fields.
/// </summary>
internal sealed class DocumentDraftConfiguration : IEntityTypeConfiguration<DocumentDraft>
{
    private const string HasFinalizedArtifactColumn = "HasFinalizedArtifact";

    /// <summary>The navigation used for loading one revision's artifact body.</summary>
    internal const string FinalizedArtifactNavigation = "_finalizedArtifact";

    /// <summary>Maps document drafts, branding snapshot columns, revision indexes and owned fields.</summary>
    public void Configure(EntityTypeBuilder<DocumentDraft> entity)
    {
        entity.HasKey(document => document.Id);
        entity.Property(document => document.Id).ValueGeneratedNever();
        entity.Property(document => document.DocumentLineageId).IsRequired();
        entity.Property(document => document.BookingId);
        entity.Property(document => document.TourId);
        entity.PrimitiveCollection(document => document.TravelerCustomerIds).IsRequired();
        entity.ToTable(table => table.HasCheckConstraint(
            DocumentDraftSchema.DraftSourceConstraint,
            "(\"BookingId\" IS NULL) <> (\"TourId\" IS NULL)"));
        entity.Property(document => document.Type).HasConversion<string>().IsRequired();
        entity.Property(document => document.Audience).HasConversion<string>().IsRequired();
        entity.Property(document => document.TemplateId).HasMaxLength(DocumentLimits.MaxTemplateIdLength).IsRequired();
        entity.Property(document => document.TemplateVersion).HasMaxLength(DocumentLimits.MaxTemplateVersionLength).IsRequired();
        entity.Property(document => document.Revision).IsRequired();
        entity.HasIndex(document => new { document.DocumentLineageId, document.Revision })
            .IsUnique()
            .HasDatabaseName(DocumentDraftSchema.RevisionUniqueIndex)
            .HasUniqueRule(DocumentDraftSchema.RevisionUniqueRule);
        entity.HasIndex(document => new { document.BookingId, document.Type, document.Revision })
            .IsUnique()
            .HasDatabaseName(DocumentDraftSchema.BookingTypeRevisionUniqueIndex)
            .HasUniqueRule(DocumentDraftSchema.RevisionUniqueRule);
        entity.HasIndex(document => new { document.TourId, document.Type, document.Revision })
            .IsUnique()
            .HasDatabaseName(DocumentDraftSchema.TourTypeRevisionUniqueIndex)
            .HasUniqueRule(DocumentDraftSchema.RevisionUniqueRule);
        entity.Property(document => document.SourceVersion).HasMaxLength(DocumentLimits.MaxSourceVersionLength).IsRequired();
        entity.Property(document => document.BrandingVersion).HasMaxLength(DocumentLimits.MaxBrandingVersionLength).IsRequired();
        entity.Property(document => document.BrandingSourceRevision).IsRequired();
        entity.Property(document => document.BrandingName).HasMaxLength(DocumentLimits.MaxBrandingNameLength).IsRequired();
        entity.Property(document => document.BrandingLogoUri)
            .HasConversion(new ValueConverter<Uri?, string?>(
                uri => uri == null ? null : uri.OriginalString,
                value => value == null ? null : new Uri(value, UriKind.Absolute)))
            .HasMaxLength(DocumentLimits.MaxBrandingLogoUriLength);
        entity.Property(document => document.BrandingPrimaryColor).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingAccentColor).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingBackgroundColor).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingTextColor).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingHeadingFontFamily).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingBodyFontFamily).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.BrandingFooterText).HasMaxLength(DocumentLimits.MaxBrandingTokenLength).IsRequired();
        entity.Property(document => document.Status).HasConversion<string>().IsRequired();
        entity.Property(document => document.RequiresManualReview).HasDefaultValue(false).IsRequired();
        entity.Property(document => document.ManualReviewReasons)
            .HasConversion<string>()
            .HasMaxLength(DocumentLimits.MaxManualReviewReasonsLength)
            .HasDefaultValue(DocumentManualReviewReasons.None)
            .IsRequired();
        entity.Property(document => document.CreatedAt).IsRequired();
        entity.Property(document => document.UpdatedAt).IsRequired();
        entity.Property(document => document.RetentionExpiresAt);
        entity.HasIndex(document => document.RetentionExpiresAt)
            .HasDatabaseName("IX_DocumentDrafts_RetentionExpiresAt_Unfinalized")
            .HasFilter("\"FinalizedAt\" IS NULL");
        entity.Property(document => document.FinalizedArtifactName).HasMaxLength(128);
        entity.Property(document => document.FinalizedArtifactLength);
        entity.Property(document => document.FinalizedArtifactSha256).HasMaxLength(DocumentArtifactBody.Sha256HexLength);
        entity.Property(document => document.FinalizedArtifactContentType);
        entity.Property(document => document.FinalizedArtifactRendererVersion);
        entity.Property(document => document.FinalizedArtifactRetentionPolicy);
        entity.Property(document => document.VoidReason).HasConversion<string>().HasMaxLength(DocumentLimits.MaxVoidReasonLength);
        entity.Property<bool>("_hasFinalizedArtifact").HasColumnName(HasFinalizedArtifactColumn);
        entity.HasOne<DocumentArtifactBody>(FinalizedArtifactNavigation)
            .WithOne()
            .HasForeignKey<DocumentArtifactBody>(body => body.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.Navigation(FinalizedArtifactNavigation).UsePropertyAccessMode(PropertyAccessMode.Field);

        entity.OwnsMany(document => document.Fields, field =>
        {
            field.ToTable("DocumentDraftFields");
            field.WithOwner().HasForeignKey("DocumentDraftId");
            field.HasKey("DocumentDraftId", nameof(DocumentField.FieldId));
            field.Property(documentField => documentField.FieldId).HasMaxLength(DocumentLimits.MaxFieldIdLength).IsRequired();
            field.Property(documentField => documentField.SortOrder).IsRequired();
            field.Property(documentField => documentField.Label).HasMaxLength(DocumentLimits.MaxFieldLabelLength).IsRequired();
            field.Property(documentField => documentField.Value).HasColumnType("text").IsRequired();
            field.Property(documentField => documentField.StaffOverride).HasMaxLength(DocumentLimits.MaxStaffOverrideLength);
            field.Property(documentField => documentField.PrivacyClassification).HasConversion<string>().IsRequired();
            field.Property(documentField => documentField.IsEditable).IsRequired();
        });
        entity.Navigation(document => document.Fields).Metadata.SetField("_fields");
        entity.Navigation(document => document.Fields).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
