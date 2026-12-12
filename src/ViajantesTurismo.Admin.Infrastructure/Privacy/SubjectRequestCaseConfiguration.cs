using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Maps data-subject request cases. Columns hold opaque codes, actors, dates and counts only.</summary>
internal sealed class SubjectRequestCaseConfiguration : IEntityTypeConfiguration<SubjectRequestCase>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SubjectRequestCase> entity)
    {
        entity.ToTable(PrivacySchema.SubjectRequestsTable, PrivacySchema.Name);
        entity.HasKey(subjectCase => subjectCase.Id).HasUniqueRule(AdminUniqueRules.CallerSentId);
        entity.Property(subjectCase => subjectCase.Id).ValueGeneratedNever();
        entity.Property(subjectCase => subjectCase.Version).IsConcurrencyToken();
        entity.Property(subjectCase => subjectCase.Kind).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength).IsRequired();
        entity.Property(subjectCase => subjectCase.Status).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength).IsRequired();
        entity.Property(subjectCase => subjectCase.SubjectCustomerId).IsRequired();
        entity.Property(subjectCase => subjectCase.CaseReference).HasMaxLength(SubjectRequestLimits.MaxCodeLength).IsRequired();
        entity.Property(subjectCase => subjectCase.ReceivedAt).IsRequired();
        entity.Property(subjectCase => subjectCase.OpenedBy).HasMaxLength(SubjectRequestLimits.MaxActorIdLength).IsRequired();
        entity.Property(subjectCase => subjectCase.OpenedAt).IsRequired();
        entity.Property(subjectCase => subjectCase.VerificationMethod).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.Property(subjectCase => subjectCase.VerificationReference).HasMaxLength(SubjectRequestLimits.MaxCodeLength);
        entity.Property(subjectCase => subjectCase.VerifiedBy).HasMaxLength(SubjectRequestLimits.MaxActorIdLength);
        entity.Property(subjectCase => subjectCase.ErasureRequestedBy).HasMaxLength(SubjectRequestLimits.MaxActorIdLength);
        entity.Property(subjectCase => subjectCase.ErasureApprovedBy).HasMaxLength(SubjectRequestLimits.MaxActorIdLength);
        entity.Property(subjectCase => subjectCase.RefusalReason).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.Property(subjectCase => subjectCase.RejectionReasonCode).HasMaxLength(SubjectRequestLimits.MaxCodeLength);
        entity.Property(subjectCase => subjectCase.ClosedBy).HasMaxLength(SubjectRequestLimits.MaxActorIdLength);
        entity.HasIndex(subjectCase => subjectCase.SubjectCustomerId);
        entity.HasIndex(subjectCase => subjectCase.OpenedAt);
    }
}
