using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Domain.Privacy;

namespace ViajantesTurismo.Admin.Infrastructure.Privacy;

/// <summary>Maps the append-only, metadata-only data-subject request audit.</summary>
internal sealed class SubjectRequestAuditConfiguration : IEntityTypeConfiguration<SubjectRequestAuditRecord>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<SubjectRequestAuditRecord> entity)
    {
        entity.ToTable(PrivacySchema.SubjectRequestAuditTable, PrivacySchema.Name);
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.Action).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength).IsRequired();
        entity.Property(record => record.Status).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength).IsRequired();
        entity.Property(record => record.ActorId).HasMaxLength(SubjectRequestLimits.MaxActorIdLength).IsRequired();
        entity.Property(record => record.VerificationMethod).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.Property(record => record.RefusalReason).HasConversion<string>().HasMaxLength(SubjectRequestLimits.MaxEnumNameLength);
        entity.HasIndex(record => new { record.CaseId, record.OccurredAtUtc });
    }
}
