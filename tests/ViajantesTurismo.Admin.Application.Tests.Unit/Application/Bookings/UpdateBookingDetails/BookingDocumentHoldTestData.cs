using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.UpdateBookingDetails;

/// <summary>Builds the booking document hold check over in-memory fakes.</summary>
internal static class BookingDocumentHoldTestData
{
    /// <summary>Creates a check for bookings that have no document, so no hold can restrain them.</summary>
    public static BookingDocumentHolds NoDocuments() => Create(new FakeDispositionHoldGuard(), null, out _);

    /// <summary>Creates a check in which the booking has one document lineage that a legal hold restrains.</summary>
    /// <param name="bookingId">The booking whose document is held.</param>
    /// <param name="guard">The guard that reports the hold and records each check.</param>
    public static BookingDocumentHolds HeldDocument(Guid bookingId, out FakeDispositionHoldGuard guard)
    {
        guard = new FakeDispositionHoldGuard();
        var holds = Create(guard, bookingId, out var holdId);
        guard.RestrainingHoldIds.Add(holdId);
        return holds;
    }

    /// <summary>Creates a check in which the booking has one document lineage and the guard decides the answer.</summary>
    /// <param name="bookingId">The booking that has a document.</param>
    /// <param name="guard">The guard to consult.</param>
    public static BookingDocumentHolds WithDocument(Guid bookingId, FakeDispositionHoldGuard guard) => Create(guard, bookingId, out _);

    /// <summary>Creates a stored tour with one booking of a principal traveler and a companion.</summary>
    public static (FakeTourStore TourStore, FakeCustomerStore Customers, Booking Booking) CoupleBooking()
    {
        var tourStore = new FakeTourStore();
        var tour = EntityBuilders.BuildTour();
        var companion = EntityBuilders.BuildCustomer(null);
        var customers = new FakeCustomerStore();
        customers.Seed(companion);
        var booking = BookingTestHelpers.AddDoubleCustomerBooking(tour, new DoubleBookingOptions(CompanionCustomerId: companion.Id)).Value.ShouldNotBeNull();
        tourStore.AddExistingTour(tour);
        return (tourStore, customers, booking);
    }

    private static BookingDocumentHolds Create(FakeDispositionHoldGuard guard, Guid? bookingId, out Guid holdId)
    {
        var now = new DateTimeOffset(2026, 11, 29, 0, 0, 0, TimeSpan.Zero);
        var store = new InMemoryDispositionHoldStore();
        var query = new FakeDocumentHoldQuery(store);
        holdId = Guid.Empty;
        if (bookingId is { } id)
        {
            var lineageId = Guid.CreateVersion7();
            query.LineagesByBooking[id] = [lineageId];
            var hold = Hold.Place(
                Guid.CreateVersion7(), DocumentHoldScopes.ForLineage(lineageId), HoldBasis.LegalClaim, "purpose-1", "authority-1", "admin-1", now, now, now.AddDays(30));
            store.Holds.Add(hold);
            holdId = hold.Id;
        }

        return new BookingDocumentHolds(query, new DocumentHoldGate(guard, store, new FakeTimeProvider(now)));
    }
}
