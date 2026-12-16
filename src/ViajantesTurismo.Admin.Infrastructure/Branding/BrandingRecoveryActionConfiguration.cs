using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Branding;

namespace ViajantesTurismo.Admin.Infrastructure.Branding;

/// <summary>EF Core mapping for the append-only Admin recovery action audit in the branding projection schema.</summary>
internal sealed class BrandingRecoveryActionConfiguration : IEntityTypeConfiguration<BrandingRecoveryActionRecord>
{
    private const int MaxKindLength = 32;

    /// <summary>Maps the action table keyed by the client request identifier with bounded text columns.</summary>
    public void Configure(EntityTypeBuilder<BrandingRecoveryActionRecord> entity)
    {
        entity.ToTable("recovery_actions", BrandingProjectionPersistenceServiceCollectionExtensions.ProjectionSchema);
        entity.HasKey(action => action.RequestId).HasUniqueRule(AdminUniqueRules.LostRace);
        entity.Property(action => action.RequestId).ValueGeneratedNever();
        entity.Property(action => action.Kind).HasConversion<string>().HasMaxLength(MaxKindLength).IsRequired();
        entity.Property(action => action.ActorId).HasMaxLength(BrandingRecoveryLimits.MaxActorIdLength).IsRequired();
        entity.Property(action => action.Reason).HasMaxLength(BrandingRecoveryLimits.MaxTextLength).IsRequired();
        entity.Property(action => action.IncidentReference).HasMaxLength(BrandingRecoveryLimits.MaxTextLength);
        entity.Property(action => action.OccurredAt).IsRequired();
    }
}
