using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SharedKernel.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Infrastructure.Payments;

/// <summary>Maps payment instruction snapshot rows to the PaymentInstructionSnapshots table.</summary>
internal sealed class PaymentInstructionConfiguration : IEntityTypeConfiguration<PaymentInstructionRow>
{
    /// <summary>Configures the document key, protected snapshot, relationships and indexes.</summary>
    public void Configure(EntityTypeBuilder<PaymentInstructionRow> entity)
    {
        entity.ToTable("PaymentInstructionSnapshots");
        entity.HasKey(row => row.DocumentId);
        entity.Property(row => row.DocumentId).ValueGeneratedNever();
        entity.Property(row => row.ProtectedSnapshot).IsRequired();
        entity.HasOne<TravelDocumentRevision>().WithOne().HasForeignKey<PaymentInstructionRow>(row => row.DocumentId).OnDelete(DeleteBehavior.Cascade);
        // WHY: An instruction is part of its document. It quotes the booking and the account and changes neither.
        entity.HasOne<Booking>().WithMany().HasForeignKey(row => row.BookingId).OnDelete(DeleteBehavior.Restrict).RaisesRecordVersion(false);
        entity.HasOne<PaymentAccountRow>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Restrict).RaisesRecordVersion(false);
        entity.HasIndex(row => row.BookingId);
        entity.HasIndex(row => row.AccountId);
    }
}
