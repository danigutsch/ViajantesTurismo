using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Returns a fixed booking source read and tour, so a test can name the missing source record.</summary>
/// <param name="bookingRead">The booking read returned for every booking identifier.</param>
/// <param name="tour">The tour returned when its identifier matches, or <see langword="null"/>.</param>
internal sealed class ScriptedDocumentSourceQuery(DocumentBookingSourceRead bookingRead, GetTourDto? tour) : IDocumentSourceQuery
{
    /// <inheritdoc />
    public Task<DocumentBookingSourceRead> ReadBooking(Guid bookingId, CancellationToken ct) => Task.FromResult(bookingRead);

    /// <inheritdoc />
    public Task<GetTourDto?> GetTourById(Guid id, CancellationToken ct) => Task.FromResult(tour?.Id == id ? tour : null);
}
