using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Maps payment history rows to the BookingPaymentHistories table.</summary>
internal sealed class PaymentHistoryConfiguration : IEntityTypeConfiguration<PaymentHistoryRow>
{
    /// <summary>Configures the booking key, concurrency token, protected state and booking relationship.</summary>
    public void Configure(EntityTypeBuilder<PaymentHistoryRow> entity)
    {
        entity.ToTable("BookingPaymentHistories");
        entity.HasKey(row => row.BookingId).HasUniqueRule(AdminUniqueRules.LostRace);
        entity.Property(row => row.BookingId).ValueGeneratedNever();
        entity.Property(row => row.Version).IsConcurrencyToken();
        entity.Property(row => row.ProtectedState).IsRequired();
        // WHY: As a part of the booking the row would also raise the version of the tour, which no payment changes. PaymentHistoryStore marks the booking.
        entity.HasOne<Booking>().WithOne().HasForeignKey<PaymentHistoryRow>(row => row.BookingId).OnDelete(DeleteBehavior.Restrict).RaisesRecordVersion(false);
    }
}
