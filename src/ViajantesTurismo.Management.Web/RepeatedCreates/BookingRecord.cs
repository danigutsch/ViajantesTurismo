using SharedKernel.HttpClients;
using SharedKernel.InputNormalization;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Management.Web.RepeatedCreates;

/// <summary>Is the booking of a create-booking form. No endpoint updates its tour, its customer and its other values together.</summary>
internal sealed class BookingRecord(IBookingsApiClient bookings) : ICreatedRecord<CreateBookingDto>
{
    /// <inheritdoc />
    public async Task<HttpOutcome> Create(CreateBookingDto request, CancellationToken ct) => await bookings.CreateBooking(request, ct);

    /// <inheritdoc />
    public async Task<HttpOutcome<CreateBookingDto>> ReadStored(CreateBookingDto request, CancellationToken ct)
    {
        var outcome = await bookings.GetBookingById(request.Id, ct);
        return outcome.Find(ToRequest);
    }

    /// <inheritdoc />
    public bool AreSame(CreateBookingDto first, CreateBookingDto second) => Comparable(first) == Comparable(second);

    private static CreateBookingDto Comparable(CreateBookingDto booking)
    {
        var hasDiscount = booking.DiscountType != DiscountTypeDto.None;
        return booking with
        {
            DiscountAmount = hasDiscount ? NumericSanitizer.SanitizePrice(booking.DiscountAmount) : 0m,
            DiscountReason = hasDiscount ? ComparableText.Notes(booking.DiscountReason) : string.Empty,
            Notes = ComparableText.Notes(booking.Notes)
        };
    }

    private static CreateBookingDto ToRequest(GetBookingDto stored) => new()
    {
        Id = stored.Id,
        TourId = stored.TourId,
        PrincipalCustomerId = stored.CustomerId,
        PrincipalBikeType = stored.PrincipalBikeType,
        CompanionCustomerId = stored.CompanionId,
        CompanionBikeType = stored.CompanionBikeType,
        RoomType = stored.RoomType,
        DiscountType = stored.DiscountType,
        DiscountAmount = stored.DiscountAmount,
        DiscountReason = stored.DiscountReason,
        Notes = stored.Notes
    };
}
