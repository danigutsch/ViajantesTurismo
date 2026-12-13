using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Infrastructure.Staff;

/// <summary>Maps the one row of the staff directory, whose version every change of a member raises.</summary>
internal sealed class StaffDirectoryConfiguration : IEntityTypeConfiguration<StaffDirectory>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<StaffDirectory> entity)
    {
        entity.ToTable(StaffSchema.DirectoryTable, StaffSchema.Name);
        entity.HasKey(directory => directory.Id).HasUniqueRule(AdminUniqueRules.LostRace);
        entity.Property(directory => directory.Id).ValueGeneratedNever();
        entity.Property(directory => directory.Version).IsConcurrencyToken();
    }
}
