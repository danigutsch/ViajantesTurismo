using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Records which booking histories a financial command staged for saving.</summary>
internal sealed class RecordingPaymentHistoryStore : IPaymentHistoryStore
{
    /// <summary>Gets the booking identifiers whose history was staged, in call order.</summary>
    public List<Guid> SavedBookingIds { get; } = [];

    /// <inheritdoc />
    public Task Save(Tour tour, Guid bookingId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        SavedBookingIds.Add(bookingId);
        return Task.CompletedTask;
    }
}
