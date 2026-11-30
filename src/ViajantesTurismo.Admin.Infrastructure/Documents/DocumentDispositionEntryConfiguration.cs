using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Maps the append-only document disposition history entries.</summary>
internal sealed class DocumentDispositionEntryConfiguration : IEntityTypeConfiguration<DocumentDispositionEntry>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DocumentDispositionEntry> entity)
    {
        entity.ToTable(DispositionHistorySchema.EntriesTable, DispositionHistorySchema.Name, table =>
        {
            table.HasCheckConstraint(
                DispositionHistorySchema.HoldPlacementCheck,
                """
                "Kind" <> 'HoldPlaced' OR ("HoldBasis" IS NOT NULL AND "PurposeCode" IS NOT NULL AND "AuthorityReference" IS NOT NULL
                    AND "EffectiveFrom" IS NOT NULL AND "ReviewDueAt" IS NOT NULL)
                """);
            table.HasCheckConstraint(
                DispositionHistorySchema.HoldChangeCheck,
                """
                "Kind" NOT IN ('HoldPlaced', 'HoldReleased') OR ("DocumentLineageId" IS NOT NULL AND "ActorId" IS NOT NULL
                    AND ("Kind" <> 'HoldReleased' OR "ReasonCode" IS NOT NULL))
                """);
            table.HasCheckConstraint(
                DispositionHistorySchema.IdempotencyPurgeCheck,
                """
                "Kind" <> 'IdempotencyEntryPurged' OR ("IdempotencyScope" IS NOT NULL AND "IdempotencyKey" IS NOT NULL)
                """);
            table.HasCheckConstraint(
                DispositionHistorySchema.HoldReleaseRequestCheck,
                """
                "Kind" NOT IN ('HoldReleaseProposed', 'HoldReleaseWithdrawn') OR ("DocumentLineageId" IS NOT NULL AND "ActorId" IS NOT NULL AND "ReleaseRequestId" IS NOT NULL AND ("Kind" <> 'HoldReleaseProposed' OR ("ReasonCode" IS NOT NULL AND "ActiveStaffCount" IS NOT NULL)))
                """);
            table.HasCheckConstraint(
                DispositionHistorySchema.RevisionFinalizedCheck,
                """
                "Kind" <> 'RevisionFinalized' OR ("DocumentLineageId" IS NOT NULL AND "ContentSha256" IS NOT NULL AND "ReasonCode" IS NOT NULL)
                """);
            table.HasCheckConstraint(
                DispositionHistorySchema.SubjectRequestCheck,
                """
                "Kind" NOT IN ('SubjectRequestOpened', 'SubjectIdentityVerified', 'SubjectAccessExportDelivered', 'SubjectErasureRequested', 'SubjectErasureCompleted', 'SubjectErasureRefused', 'SubjectRequestRejected') OR ("SubjectCustomerId" IS NOT NULL AND "SubjectRequestKind" IS NOT NULL AND "ActorId" IS NOT NULL)
                """);
        });
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.Kind).HasConversion<string>().HasMaxLength(DocumentDispositionLimits.MaxKindLength).IsRequired();
        entity.Property(record => record.TargetId).IsRequired();
        entity.Property(record => record.OccurredAt).IsRequired();
        entity.Property(record => record.HoldBasis).HasMaxLength(DocumentDispositionLimits.MaxBasisLength);
        entity.Property(record => record.PurposeCode).HasMaxLength(DocumentDispositionLimits.MaxCodeLength);
        entity.Property(record => record.AuthorityReference).HasMaxLength(DocumentDispositionLimits.MaxCodeLength);
        entity.Property(record => record.ActorId).HasMaxLength(DocumentDispositionLimits.MaxCodeLength);
        entity.Property(record => record.ReasonCode).HasMaxLength(DocumentDispositionLimits.MaxCodeLength);
        entity.Property(record => record.IdempotencyScope).HasMaxLength(DocumentDispositionLimits.MaxIdempotencyScopeLength);
        entity.Property(record => record.IdempotencyKey).HasMaxLength(DocumentDispositionLimits.MaxIdempotencyKeyLength);
        entity.Property(record => record.ContentSha256).HasMaxLength(DocumentDispositionLimits.ContentSha256Length);
        entity.Property(record => record.SubjectRequestKind).HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.Property(record => record.VerificationMethod).HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.HasIndex(record => record.OccurredAt);
    }
}
