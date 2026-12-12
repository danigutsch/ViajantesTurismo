using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Holds selected booking reads open so a test can finish a newer load before an older one answers.</summary>
internal sealed class GatedBookingsApiClient(IBookingsApiClient inner) : IBookingsApiClient
{
    private TaskCompletionSource? _started;
    private TaskCompletionSource? _release;

    /// <summary>Holds the next booking read until <see cref="Release"/> is called and returns a signal that it started.</summary>
    public Task HoldNextRead()
    {
        _started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return _started.Task;
    }

    /// <summary>Lets the held booking read answer.</summary>
    public void Release() => _release?.TrySetResult();

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingDto>> GetBookingById(Guid id, CancellationToken ct)
    {
        var outcome = await inner.GetBookingById(id, ct);
        if (_started is { } started && _release is { } release)
        {
            _started = null;
            started.TrySetResult();
            await release.Task.WaitAsync(ct);
        }
        return outcome;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingPageDto>> GetBookingPage(int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        await inner.GetBookingPage(page, sort, descending, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingHistoryPageDto>> GetTourBookingPage(Guid tourId, int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        await inner.GetTourBookingPage(tourId, page, sort, descending, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<GetBookingHistoryPageDto>> GetCustomerBookingPage(Guid customerId, int page, BookingPageSort sort, bool descending, CancellationToken ct) =>
        await inner.GetCustomerBookingPage(customerId, page, sort, descending, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CreateBooking(CreateBookingDto dto, CancellationToken ct) => await inner.CreateBooking(dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingDiscount(Guid id, UpdateBookingDiscountDto dto, CancellationToken ct) => await inner.UpdateBookingDiscount(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingDetails(Guid id, UpdateBookingDetailsDto dto, CancellationToken ct) => await inner.UpdateBookingDetails(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> UpdateBookingNotes(Guid id, UpdateBookingNotesDto dto, CancellationToken ct) => await inner.UpdateBookingNotes(id, dto, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CancelBooking(Guid id, CancellationToken ct) => await inner.CancelBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> ConfirmBooking(Guid id, CancellationToken ct) => await inner.ConfirmBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> CompleteBooking(Guid id, CancellationToken ct) => await inner.CompleteBooking(id, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome> DeleteBooking(Guid id, CancellationToken ct) => await inner.DeleteBooking(id, ct);
}
