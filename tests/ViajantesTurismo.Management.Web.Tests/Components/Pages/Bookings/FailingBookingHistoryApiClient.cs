using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

/// <summary>Fails every owner history read with the given exception and forwards all other calls.</summary>
internal sealed class FailingBookingHistoryApiClient(IBookingsApiClient inner, Exception failure) : IBookingsApiClient
{
    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingPageDto>> GetBookingPage(int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        await inner.GetBookingPage(page, sort, descending, ct);

    /// <inheritdoc />
    public Task<HttpOutcome<GetBookingHistoryPageDto>> GetTourBookingPage(Guid tourId, int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        Task.FromException<HttpOutcome<GetBookingHistoryPageDto>>(failure);

    /// <inheritdoc />
    public Task<HttpOutcome<GetBookingHistoryPageDto>> GetCustomerBookingPage(Guid customerId, int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        Task.FromException<HttpOutcome<GetBookingHistoryPageDto>>(failure);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingDto>> GetBookingById(Guid id, CancellationToken ct) => await inner.GetBookingById(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CreateBooking(CreateBookingDto dto, CancellationToken ct) => await inner.CreateBooking(dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingDiscount(Guid id, UpdateBookingDiscountDto dto, CancellationToken ct) =>
        await inner.UpdateBookingDiscount(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingDetails(Guid id, UpdateBookingDetailsDto dto, CancellationToken ct) =>
        await inner.UpdateBookingDetails(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingNotes(Guid id, UpdateBookingNotesDto dto, CancellationToken ct) =>
        await inner.UpdateBookingNotes(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CancelBooking(Guid id, CancellationToken ct) => await inner.CancelBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> ConfirmBooking(Guid id, CancellationToken ct) => await inner.ConfirmBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CompleteBooking(Guid id, CancellationToken ct) => await inner.CompleteBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> DeleteBooking(Guid id, CancellationToken ct) => await inner.DeleteBooking(id, ct);
}
