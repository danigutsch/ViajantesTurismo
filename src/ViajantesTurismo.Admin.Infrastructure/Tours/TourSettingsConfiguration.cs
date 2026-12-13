using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.BuildingBlocks;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>Maps the one row of company-wide choices for new tours.</summary>
internal sealed class TourSettingsConfiguration : IEntityTypeConfiguration<TourSettings>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<TourSettings> entity)
    {
        entity.HasKey(settings => settings.Id).HasUniqueRule(AdminUniqueRules.LostRace);
        entity.Property(settings => settings.Id).ValueGeneratedNever();
        entity.Property(settings => settings.Version).IsRecordVersion();
        entity.Property(settings => settings.DefaultCurrency).HasMaxLength(AdminDomainLimits.CurrencyCodeLength)
            .HasConversion(currency => currency.Code, code => Currency.Restore(code)).IsRequired();
    }
}
