using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Maps staff members; one entry per authenticated subject.</summary>
internal sealed class StaffMemberConfiguration : IEntityTypeConfiguration<StaffMember>
{
    private const int MaxRoleLength = 16;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StaffMember> entity)
    {
        entity.ToTable(StaffSchema.MembersTable, StaffSchema.Name);
        entity.HasKey(member => member.Id).HasUniqueRule(AdminUniqueRules.CallerSentId);
        entity.Property(member => member.Id).ValueGeneratedNever();
        entity.Property(member => member.SubjectId).HasMaxLength(StaffDirectoryLimits.MaxSubjectIdLength).IsRequired();
        entity.Property(member => member.DisplayName).HasMaxLength(StaffDirectoryLimits.MaxDisplayNameLength).IsRequired();
        entity.Property(member => member.Role).HasConversion<string>().HasMaxLength(MaxRoleLength).IsRequired();
        entity.Property(member => member.IsActive).IsRequired();
        entity.Property(member => member.RegisteredAt).IsRequired();
        entity.HasOne<StaffDirectory>().WithMany().HasForeignKey(member => member.DirectoryId).IsRequired().OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(member => member.SubjectId).IsUnique().HasUniqueRule(AdminUniqueRules.LostRace);
        entity.HasIndex(member => member.IsActive);
    }
}
