using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.ApiClients;

/// <summary>
/// Builds canned tour and booking payloads for the admin API client tests.
/// </summary>
internal static class AdminApiClientTestsHelpers
{
    /// <summary>
    /// JSON body of a single tour response with identifier TOUR-1.
    /// </summary>
    public const string TourJson = """
        {
          "id":"11111111-1111-1111-1111-111111111111",
          "identifier":"TOUR-1",
          "name":"First tour",
          "startDate":"2026-08-01",
          "endDate":"2026-08-08",
          "price":1200,
          "singleRoomSupplementPrice":300,
          "regularBikePrice":80,
          "eBikePrice":160,
          "currency":"EUR",
          "includedServices":["Guide"],
          "minCustomers":4,
          "maxCustomers":12,
          "currentCustomerCount":3
        }
        """;

    /// <summary>
    /// JSON body of a single booking response for Ada Lovelace on TOUR-1.
    /// </summary>
    public const string BookingJson = """
        {
          "id":"11111111-1111-1111-1111-111111111111",
          "tourId":"22222222-2222-2222-2222-222222222222",
          "tourIdentifier":"TOUR-1",
          "tourName":"First tour",
          "customerId":"33333333-3333-3333-3333-333333333333",
          "customerName":"Ada Lovelace",
          "roomType":0,
          "principalBikeType":1,
          "companionBikeType":null,
          "bookingDate":"2026-07-01T00:00:00",
          "status":1,
          "paymentStatus":0,
          "totalPrice":1200,
          "discountType":0,
          "discountAmount":0,
          "currency":"EUR",
          "payments":[],
          "amountPaid":0,
          "remainingBalance":1200
        }
        """;

    /// <summary>
    /// Builds a valid create-tour request matching <see cref="TourJson" />.
    /// </summary>
    public static CreateTourDto CreateTour() =>
        new()
        {
            Id = Guid.CreateVersion7(),
            Identifier = "TOUR-1",
            Name = "First tour",
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 8),
            Price = 1200,
            SingleRoomSupplementPrice = 300,
            RegularBikePrice = 80,
            EBikePrice = 160,
            Currency = "EUR",
            IncludedServices = ["Guide"],
            MinCustomers = 4,
            MaxCustomers = 12
        };

    /// <summary>
    /// Builds a valid update-tour request that changes the name, prices and services.
    /// </summary>
    public static UpdateTourDto UpdateTour() =>
        new()
        {
            Identifier = "TOUR-1",
            Name = "Updated tour",
            StartDate = new DateOnly(2026, 8, 1),
            EndDate = new DateOnly(2026, 8, 8),
            Price = 1300,
            SingleRoomSupplementPrice = 350,
            RegularBikePrice = 90,
            EBikePrice = 170,
            Currency = "EUR",
            IncludedServices = ["Guide", "Hotel"],
            MinCustomers = 4,
            MaxCustomers = 12
        };

    /// <summary>
    /// Builds a valid create-booking request for a regular bike in a double-occupancy room.
    /// </summary>
    public static CreateBookingDto CreateBooking() =>
        new()
        {
            Id = Guid.CreateVersion7(),
            TourId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            PrincipalCustomerId = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            PrincipalBikeType = BikeTypeDto.Regular,
            RoomType = RoomTypeDto.DoubleOccupancy
        };

    /// <summary>
    /// Builds a valid update-booking-details request for a regular bike in a double-occupancy room.
    /// </summary>
    public static UpdateBookingDetailsDto UpdateBookingDetails() =>
        new()
        {
            RoomType = RoomTypeDto.DoubleOccupancy,
            PrincipalBikeType = BikeTypeDto.Regular
        };

    /// <summary>
    /// Builds a 10 percent returning-customer discount request.
    /// </summary>
    public static UpdateBookingDiscountDto UpdateBookingDiscount() =>
        new()
        {
            DiscountType = DiscountTypeDto.Percentage,
            DiscountAmount = 10,
            DiscountReason = "Returning customer"
        };

}
