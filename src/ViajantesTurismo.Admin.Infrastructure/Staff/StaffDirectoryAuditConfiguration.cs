using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Maps the append-only, metadata-only staff directory audit.</summary>
internal sealed class StaffDirectoryAuditConfiguration : IEntityTypeConfiguration<StaffDirectoryAuditRecord>
{
    private const int MaxChangeLength = 32;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StaffDirectoryAuditRecord> entity)
    {
        entity.ToTable(StaffSchema.DirectoryAuditTable, StaffSchema.Name);
        entity.HasKey(record => record.Id);
        entity.Property(record => record.Id).ValueGeneratedNever();
        entity.Property(record => record.Change).HasConversion<string>().HasMaxLength(MaxChangeLength).IsRequired();
        entity.Property(record => record.DeactivationReason).HasConversion<string>().HasMaxLength(MaxChangeLength);
        entity.Property(record => record.ActorId).HasMaxLength(StaffDirectoryLimits.MaxSubjectIdLength).IsRequired();
        entity.HasIndex(record => new { record.MemberId, record.OccurredAtUtc });
    }
}
