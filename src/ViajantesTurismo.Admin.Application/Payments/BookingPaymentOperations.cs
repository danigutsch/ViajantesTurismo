using SharedKernel.Idempotency;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Changes the financial history of one booking through its Tour. The save raises the Tour version, so a concurrent change of the Tour makes one of both fail.</summary>
public sealed class BookingPaymentOperations(ITourStore tours, IPaymentHistoryStore histories, PaymentCommandIdempotency idempotency)
{
    /// <summary>Applies a booking financial operation inside the command's transaction.</summary>
    public async ValueTask<Result<Guid>> Execute(Guid bookingId, string scope, IdempotencyKey key, string fingerprint, Func<Tour, Task<Result<Guid>>> mutate, CancellationToken ct) =>
        await idempotency.Execute(scope, key, fingerprint, async () =>
        {
            var tour = await tours.GetByBookingId(bookingId, ct);
            if (tour is null)
            {
                return Result.NotFound(detail: "Booking not found.").ConvertError<Guid>();
            }
            var result = await mutate(tour);
            if (result.IsFailure)
            {
                return result;
            }
            await histories.Save(tour, bookingId, ct);
            return result;
        }, ct);
}
