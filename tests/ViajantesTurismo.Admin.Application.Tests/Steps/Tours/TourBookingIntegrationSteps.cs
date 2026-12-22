using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourBookingIntegrationSteps(BookingContext bookingContext, TourContext tourContext)
{
    [Given("a tour exists")]
    public void GivenATourExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour();
    }

    [Given("a customer exists")]
    public static void GivenACustomerExists()
    {
        // WHY: Customers are identified by id alone in these scenarios; the domain does not look them up.
    }

    [Given("a tour exists with a pending booking")]
    [Given("a tour exists with a booking")]
    public void GivenATourExistsWithAPendingBooking()
    {
        tourContext.Tour = EntityBuilders.BuildTour();
        bookingContext.HavePending(tourContext);
    }

    [Given("a tour exists with a confirmed booking")]
    public void GivenATourExistsWithAConfirmedBooking()
    {
        tourContext.Tour = EntityBuilders.BuildTour();
        bookingContext.HaveConfirmed(tourContext);
    }

    [Given("a tour exists with a cancelled booking")]
    public void GivenATourExistsWithACancelledBooking()
    {
        tourContext.Tour = EntityBuilders.BuildTour();
        bookingContext.HaveCancelled(tourContext);
    }

    [Given("a tour exists with a completed booking")]
    public void GivenATourExistsWithACompletedBooking()
    {
        tourContext.Tour = EntityBuilders.BuildTour();
        bookingContext.HaveCompleted(tourContext);
    }

    [Given(@"a tour exists with a booking priced at (.*) and notes ""(.*)""")]
    public void GivenATourExistsWithABookingPricedAtAndNotes(decimal price, string notes)
    {
        tourContext.Tour = EntityBuilders.BuildTour();
        bookingContext.HavePending(tourContext, BookingRequests.For(notes: notes));
        bookingContext.Booking.TotalPrice.ShouldBe(price);
    }

    [When("I add a booking for the customer to the tour with price (.*)")]
    public void WhenIAddABookingForTheCustomerToTheTourWithPrice(decimal price)
    {
        bookingContext.Booking = tourContext.AddBooking(BookingRequests.For()).ShouldBeSuccess();
        bookingContext.Booking.TotalPrice.ShouldBe(price);
    }

    [When(@"I add a booking to tour with bike type ""(.*)"" and no companion")]
    public void WhenIAddABookingToTourWithBikeTypeAndNoCompanion(string bikeTypeString)
    {
        var result = tourContext.AddBooking(BookingRequests.For(bike: Enum.Parse<BikeType>(bikeTypeString)));
        bookingContext.BookingCreationResult = result;
        bookingContext.Booking = result.ShouldBeSuccess();
    }

    [When(@"I add a booking to tour with room type ""(.*)""")]
    public void WhenIAddABookingToTourWithRoomType(string roomTypeString)
    {
        var result = tourContext.AddBooking(BookingRequests.For(room: Enum.Parse<RoomType>(roomTypeString)));
        bookingContext.BookingCreationResult = result;
        bookingContext.Booking = result.ShouldBeSuccess();
    }

    [When("I remove the booking from the tour")]
    public void WhenIRemoveTheBookingFromTheTour()
    {
        var result = tourContext.Tour.RemoveBooking(bookingContext.Booking.Id);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("I try to confirm a non-existent booking")]
    public void WhenITryToConfirmANonExistentBooking() => bookingContext.BookingOperationResult = tourContext.Tour.ConfirmBooking(Guid.CreateVersion7());

    [When("I try to remove a non-existent booking")]
    public void WhenITryToRemoveANonExistentBooking() => bookingContext.BookingOperationResult = tourContext.Tour.RemoveBooking(Guid.CreateVersion7());

    [When("I try to cancel a non-existent booking")]
    public void WhenITryToCancelANonExistentBooking() => bookingContext.BookingOperationResult = tourContext.Tour.CancelBooking(Guid.CreateVersion7());

    [When("I try to complete a non-existent booking")]
    public void WhenITryToCompleteANonExistentBooking() => bookingContext.BookingOperationResult = tourContext.Tour.CompleteBooking(Guid.CreateVersion7());

    [When("I try to update notes for a non-existent booking")]
    public void WhenITryToUpdateNotesForANonExistentBooking() => bookingContext.BookingOperationResult = tourContext.Tour.UpdateBookingNotes(Guid.CreateVersion7(), "Some notes");

    [Then("the tour should have the booking")]
    public void ThenTheTourShouldHaveTheBooking()
    {
        tourContext.Tour.Bookings.ShouldContain(bookingContext.Booking);
    }

    [Then("the booking should be in pending status")]
    public void ThenTheBookingShouldBeInPendingStatus()
    {
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Pending);
    }

    [Then("the tour should not have the booking")]
    public void ThenTheTourShouldNotHaveTheBooking()
    {
        tourContext.Tour.Bookings.ShouldNotContain(bookingContext.Booking);
    }
}
