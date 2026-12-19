using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Domain;

namespace ViajantesTurismo.Admin.Infrastructure.Tours;

/// <summary>Maps the tour aggregate, owned schedule, pricing and capacity, and cascading bookings.</summary>
internal sealed class TourConfiguration : IEntityTypeConfiguration<Tour>
{
    /// <summary>Configures the tour key, unique identifier, owned value objects and bookings.</summary>
    public void Configure(EntityTypeBuilder<Tour> entity)
    {
        entity.HasKey(tour => tour.Id).HasUniqueRule(AdminUniqueRules.CallerSentId);
        entity.Property(tour => tour.Id).ValueGeneratedNever();
        entity.Property(tour => tour.Version).IsRecordVersion();

        entity.HasIndex(tour => tour.Identifier).IsUnique().HasUniqueRule(AdminUniqueRules.LostRace);
        entity.HasIndex(tour => tour.RetirementId).IsUnique().HasUniqueRule(AdminUniqueRules.RetirementId);
        entity.ToTable(table => table.HasCheckConstraint(
            "CK_Tours_RetirementState",
            $"""
            ("{nameof(Tour.RetirementId)}" IS NULL) = ("{nameof(Tour.RetiredAt)}" IS NULL)
            AND ("{nameof(Tour.CatalogRetirementAppliedAt)}" IS NULL OR "{nameof(Tour.RetirementId)}" IS NOT NULL)
            """));

        entity.Property(tour => tour.Identifier).IsRequired().HasMaxLength(AdminDomainLimits.MaxDefaultLength);
        entity.Property(tour => tour.Name).IsRequired().HasMaxLength(AdminDomainLimits.MaxNameLength);

        entity.OwnsOne(tour => tour.Schedule, schedule =>
        {
            schedule.Property(s => s.StartDate).HasColumnName("StartDate").HasColumnType("date").IsRequired();
            schedule.Property(s => s.EndDate).HasColumnName("EndDate").HasColumnType("date").IsRequired();
        });

        entity.OwnsOne(tour => tour.Pricing, pricing =>
        {
            pricing.Property(p => p.BasePrice).HasColumnName("Price").IsRequired();
            pricing.Property(p => p.SingleRoomSupplementPrice).HasColumnName("SingleRoomSupplementPrice").IsRequired();
            pricing.Property(p => p.RegularBikePrice).HasColumnName("RegularBikePrice").IsRequired();
            pricing.Property(p => p.EBikePrice).HasColumnName("EBikePrice").IsRequired();
            pricing.Property(p => p.Currency).HasColumnName("Currency").HasMaxLength(AdminDomainLimits.CurrencyCodeLength).HasConversion(currency => currency.Code, code => Currency.Restore(code)).IsRequired();
        });

        entity.OwnsOne(tour => tour.Capacity, capacity =>
        {
            capacity.Property(c => c.MinCustomers).HasColumnName("MinCustomers").IsRequired();
            capacity.Property(c => c.MaxCustomers).HasColumnName("MaxCustomers").IsRequired();
        });

        entity.PrimitiveCollection<string[]>("_includedServices")
            .HasColumnName("IncludedServices")
            .IsRequired();

        // WHY: The capacity, the dates and the currency of a tour depend on its bookings, so a change of a booking changes the tour too.
        entity.HasMany(tour => tour.Bookings)
            .WithOne()
            .HasForeignKey(booking => booking.TourId)
            .OnDelete(DeleteBehavior.Cascade)
            .RaisesRecordVersion()
            .Metadata.PrincipalToDependent!.SetField("_bookings");
    }
}
