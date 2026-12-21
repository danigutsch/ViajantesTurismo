using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public sealed class BookingLifecycleSteps(BookingContext bookingContext, TourContext tourContext)
{
    [Given("I am authenticated as a tour operator")]
    public static void GivenIAmAuthenticatedAsATourOperator()
    {
        // WHY: The domain has no notion of the caller; the sentence only sets the scene.
    }

    [Given("a pending booking exists")]
    public void GivenAPendingBookingExists()
    {
        tourContext.HaveEurTour();
        bookingContext.HavePending(tourContext);
    }

    [Given("a confirmed booking exists")]
    public void GivenAConfirmedBookingExists()
    {
        tourContext.HaveEurTour();
        bookingContext.HaveConfirmed(tourContext);
    }

    [Given("a confirmed booking with a companion exists")]
    public void GivenAConfirmedBookingWithACompanionExists()
    {
        tourContext.HaveEurTour();
        bookingContext.HaveConfirmed(tourContext, BookingRequests.For(companionId: Guid.CreateVersion7(), companionBike: BikeType.EBike));
    }

    [Given("a cancelled booking exists")]
    public void GivenACancelledBookingExists()
    {
        tourContext.HaveEurTour();
        bookingContext.HaveCancelled(tourContext);
    }

    [Given("a completed booking exists")]
    public void GivenACompletedBookingExists()
    {
        tourContext.HaveEurTour();
        bookingContext.HaveCompleted(tourContext);
    }

    [When("the operator confirms the booking")]
    [When("I confirm the booking through the tour")]
    public void WhenTheOperatorConfirmsTheBooking() => tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id).ShouldBeSuccess();

    [When("the operator cancels the booking")]
    [When("I cancel the booking through the tour")]
    public void WhenTheOperatorCancelsTheBooking() => tourContext.Tour.CancelBooking(bookingContext.Booking.Id).ShouldBeSuccess();

    [When("the operator completes the booking")]
    [When("I complete the booking through the tour")]
    public void WhenTheOperatorCompletesTheBooking() => tourContext.Tour.CompleteBooking(bookingContext.Booking.Id).ShouldBeSuccess();

    [When("the operator tries to confirm the booking")]
    [When("I try to confirm the booking through the tour")]
    public void WhenTheOperatorTriesToConfirmTheBooking() => bookingContext.BookingOperationResult = tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);

    [When("the operator tries to cancel the booking")]
    [When("I try to cancel the booking through the tour")]
    public void WhenTheOperatorTriesToCancelTheBooking() => bookingContext.BookingOperationResult = tourContext.Tour.CancelBooking(bookingContext.Booking.Id);

    [When("the operator tries to complete the booking")]
    [When("I try to complete the booking through the tour")]
    public void WhenTheOperatorTriesToCompleteTheBooking() => bookingContext.BookingOperationResult = tourContext.Tour.CompleteBooking(bookingContext.Booking.Id);

    [When(@"the operator updates the notes to ""(.*)""")]
    [When(@"I update the booking notes to ""(.*)"" through the tour")]
    public void WhenTheOperatorUpdatesTheNotesTo(string notes) => tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, notes).ShouldBeSuccess();

    [When("the operator updates the notes to null")]
    [When("I update the booking notes to null through the tour")]
    public void WhenTheOperatorUpdatesTheNotesToNull() => tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, null).ShouldBeSuccess();

    [When("the operator tries to update the notes to a string longer than (.*) characters")]
    public void WhenTheOperatorTriesToUpdateTheNotesToAStringLongerThanCharacters(int maxLength) => bookingContext.BookingOperationResult = tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, new string('A', maxLength + 1));

    [When("the Admin records and approves EUR credit for the full amount")]
    public void WhenTheOperatorRecordsAPaymentForTheFullAmount()
    {
        bookingContext.RecordAndApproveCredit(tourContext.Tour, bookingContext.Booking.TotalPrice);
    }

    [When("the Admin records and approves EUR credit for {int} percent of the total")]
    public void WhenTheOperatorRecordsAPaymentForPercentOfTheTotal(int percentage)
    {
        var amount = bookingContext.Booking.TotalPrice * (percentage / 100m);
        bookingContext.RecordAndApproveCredit(tourContext.Tour, amount);
    }

    [When("the operator attempts to remove the booking")]
    public void WhenTheOperatorAttemptsToRemoveTheBooking() => bookingContext.BookingOperationResult = tourContext.Tour.RemoveBooking(bookingContext.Booking.Id);

    [When("the operator tries to change the booked services")]
    public void WhenTheOperatorTriesToChangeTheBookedServices()
    {
        var result = tourContext.Tour.UpdateBookingDetails(
            bookingContext.Booking.Id,
            bookingContext.Booking.RoomType,
            bookingContext.Booking.PrincipalCustomer.BikeType,
            bookingContext.Booking.CompanionCustomer?.CustomerId,
            bookingContext.Booking.CompanionCustomer?.BikeType);
        bookingContext.BookingOperationResult = result;
    }

    [When("the operator removes the booking")]
    public void WhenTheOperatorRemovesTheBooking()
    {
        var result = tourContext.Tour.RemoveBooking(bookingContext.Booking.Id);
        result.ShouldBeSuccess();
        bookingContext.BookingOperationResult = result;
    }

    [Then("the removal should fail")]
    [Then("the operation should fail")]
    public void ThenTheRemovalShouldFail() => bookingContext.BookingOperationResult.ShouldHaveFailed();

    [Then("the booking should be removed successfully")]
    public void ThenTheBookingShouldBeRemovedSuccessfully() => bookingContext.BookingOperationResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then("the booking should count as {int} participant")]
    [Then("the booking should count as {int} participants")]
    public void ThenTheBookingShouldCountAsParticipants(int participantCount)
    {
        bookingContext.Booking.ParticipantCount.ShouldBe(participantCount);
    }
}
