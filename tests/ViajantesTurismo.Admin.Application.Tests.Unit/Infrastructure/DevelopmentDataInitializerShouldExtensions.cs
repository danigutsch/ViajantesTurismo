using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

/// <summary>Assertions on the database state that <see cref="DevelopmentDataInitializerScenario" /> reads.</summary>
internal static class DevelopmentDataInitializerShouldExtensions
{
    private static readonly string[] ExpectedTourIdentifiers = ["CITY001", "CULT001", "FOWI003", "HIST002", "NATR001"];
    private static readonly BookingStatus[] CityBookingStatuses = [BookingStatus.Confirmed, BookingStatus.Confirmed, BookingStatus.Cancelled];
    private static readonly BookingStatus[] CultureBookingStatuses = [BookingStatus.Confirmed, BookingStatus.Confirmed];
    private static readonly BookingStatus[] FoodAndWineBookingStatuses = [BookingStatus.Pending];
    private static readonly BookingStatus[] HistoryBookingStatuses = [BookingStatus.Pending, BookingStatus.Confirmed];
    private static readonly BookingStatus[] NatureBookingStatuses = [BookingStatus.Confirmed, BookingStatus.Completed];

    /// <summary>Asserts the full development seed: 5 tours, 15 customers, 10 bookings and no documents.</summary>
    public static async Task ShouldContainDevelopmentData(this DevelopmentDataInitializerScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var (tourCount, customerCount, bookingCount) = await scenario.CountSeed(ct);
        var (documentCount, documentRevisionCount, documentAuditCount) = await scenario.CountDocuments(ct);

        tourCount.ShouldBe(5);
        customerCount.ShouldBe(15);
        bookingCount.ShouldBe(10);
        documentCount.ShouldBe(0);
        documentRevisionCount.ShouldBe(0);
        documentAuditCount.ShouldBe(0);
    }

    /// <summary>Asserts the seeded tour identifiers and the booking statuses of each tour.</summary>
    public static async Task ShouldContainExpectedBookingStatuses(this DevelopmentDataInitializerScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var tours = await scenario.ReadToursWithBookings(ct);

        tours.Select(static tour => tour.Identifier).ShouldBe(ExpectedTourIdentifiers);
        tours[0].Bookings.Select(static booking => booking.Status).Order().ToArray().ShouldBe(CityBookingStatuses);
        tours[1].Bookings.Select(static booking => booking.Status).Order().ToArray().ShouldBe(CultureBookingStatuses);
        tours[2].Bookings.Select(static booking => booking.Status).ToArray().ShouldBe(FoodAndWineBookingStatuses);
        tours[3].Bookings.Select(static booking => booking.Status).Order().ToArray().ShouldBe(HistoryBookingStatuses);
        tours[4].Bookings.Select(static booking => booking.Status).Order().ToArray().ShouldBe(NatureBookingStatuses);
    }

    /// <summary>Asserts the expected tour count with no customers or bookings.</summary>
    public static async Task ShouldContainOnlyTours(this DevelopmentDataInitializerScenario scenario, int expectedTourCount, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var (tourCount, customerCount, bookingCount) = await scenario.CountSeed(ct);

        tourCount.ShouldBe(expectedTourCount);
        customerCount.ShouldBe(0);
        bookingCount.ShouldBe(0);
    }

    /// <summary>Asserts there are no tours, customers or bookings.</summary>
    public static async Task ShouldNotContainDevelopmentData(this DevelopmentDataInitializerScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var (tourCount, customerCount, bookingCount) = await scenario.CountSeed(ct);

        tourCount.ShouldBe(0);
        customerCount.ShouldBe(0);
        bookingCount.ShouldBe(0);
    }

    /// <summary>Asserts that all 10 bookings are pending.</summary>
    public static async Task ShouldContainPendingBookingCheckpoint(this DevelopmentDataInitializerScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var bookings = await scenario.ReadBookingsWithoutTracking(ct);

        bookings.Length.ShouldBe(10);
        bookings.Count(static booking => booking.Status == BookingStatus.Pending).ShouldBe(10);
    }

    /// <summary>Asserts the status, payment status and paid ratio of each seeded booking by customer.</summary>
    public static async Task ShouldContainExpectedDevelopmentBookingStates(this DevelopmentDataInitializerScenario scenario, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        var customers = await scenario.ReadCustomersWithoutTracking(ct);
        var bookings = await scenario.ReadBookingsWithoutTracking(ct);
        var bookingsByCustomer = bookings.ToDictionary(
            static booking => booking.PrincipalCustomer.CustomerId);
        var expected = new (Guid CustomerId, BookingStatus Status, PaymentStatus PaymentStatus, decimal PaidRatio)[]
        {
            (customers[0].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m),
            (customers[1].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m),
            (customers[2].Id, BookingStatus.Pending, PaymentStatus.Unpaid, 0m),
            (customers[3].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m),
            (customers[5].Id, BookingStatus.Completed, PaymentStatus.Unpaid, 0m),
            (customers[6].Id, BookingStatus.Cancelled, PaymentStatus.Unpaid, 0m),
            (customers[7].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m),
            (customers[9].Id, BookingStatus.Pending, PaymentStatus.Unpaid, 0m),
            (customers[4].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m),
            (customers[8].Id, BookingStatus.Confirmed, PaymentStatus.Unpaid, 0m)
        };
        var actual = expected
            .Select(item =>
            {
                var booking = bookingsByCustomer[item.CustomerId];
                var paidRatio = booking.AmountPaid / booking.TotalPrice;
                return (item.CustomerId, booking.Status, booking.PaymentStatus, paidRatio);
            })
            .ToArray();

        actual.ShouldBe(expected);
    }
}
