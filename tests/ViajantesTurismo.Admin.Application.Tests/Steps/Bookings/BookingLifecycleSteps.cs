using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public sealed class BookingLifecycleSteps(BookingContext bookingContext, TourContext tourContext)
{
    [Given("I am authenticated as a tour operator")]
    public static void GivenIAmAuthenticatedAsATourOperator()
    {
        true.ShouldBeTrue();
    }

    [Given("a pending booking exists")]
    public void GivenAPendingBookingExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        result.IsSuccess.ShouldBeTrue();
        bookingContext.Booking = result.Value;
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Pending);
    }

    [Given("a confirmed booking exists")]
    public void GivenAConfirmedBookingExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        result.IsSuccess.ShouldBeTrue();
        bookingContext.Booking = result.Value;
        tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Confirmed);
    }

    [Given("a confirmed booking with a companion exists")]
    public void GivenAConfirmedBookingWithACompanionExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var principalCustomerId = Guid.CreateVersion7();
        var companionCustomerId = Guid.CreateVersion7();
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            principalCustomerId,
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None,
            companionCustomerId,
            BikeType.EBike), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        result.IsSuccess.ShouldBeTrue();
        bookingContext.Booking = result.Value;
        var confirmResult = tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);
        confirmResult.IsSuccess.ShouldBeTrue();
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Confirmed);
    }

    [Given("a cancelled booking exists")]
    public void GivenACancelledBookingExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var addResult = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        addResult.IsSuccess.ShouldBeTrue();
        bookingContext.Booking = addResult.Value;
        var result = tourContext.Tour.CancelBooking(bookingContext.Booking.Id);
        result.IsSuccess.ShouldBeTrue();
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Cancelled);
    }

    [Given("a completed booking exists")]
    public void GivenACompletedBookingExists()
    {
        tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(Currency: Currency.Eur)));
        var addResult = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        addResult.IsSuccess.ShouldBeTrue();
        bookingContext.Booking = addResult.Value;
        var confirmResult = tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);
        confirmResult.IsSuccess.ShouldBeTrue();
        var completeResult = tourContext.Tour.CompleteBooking(bookingContext.Booking.Id);
        completeResult.IsSuccess.ShouldBeTrue();
        bookingContext.Booking.Status.ShouldBe(BookingStatus.Completed);
    }

    [When("the operator confirms the booking")]
    public void WhenTheOperatorConfirmsTheBooking()
    {
        var result = tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("the operator cancels the booking")]
    public void WhenTheOperatorCancelsTheBooking()
    {
        var result = tourContext.Tour.CancelBooking(bookingContext.Booking.Id);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("the operator completes the booking")]
    public void WhenTheOperatorCompletesTheBooking()
    {
        var result = tourContext.Tour.CompleteBooking(bookingContext.Booking.Id);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("the operator tries to confirm the booking")]
    public void WhenTheOperatorTriesToConfirmTheBooking()
    {
        var result = tourContext.Tour.ConfirmBooking(bookingContext.Booking.Id);
        bookingContext.BookingOperationResult = result;
    }

    [When("the operator tries to cancel the booking")]
    public void WhenTheOperatorTriesToCancelTheBooking()
    {
        var result = tourContext.Tour.CancelBooking(bookingContext.Booking.Id);
        bookingContext.BookingOperationResult = result;
    }

    [When("the operator tries to complete the booking")]
    public void WhenTheOperatorTriesToCompleteTheBooking()
    {
        var result = tourContext.Tour.CompleteBooking(bookingContext.Booking.Id);
        bookingContext.BookingOperationResult = result;
    }

    [When(@"the operator updates the notes to ""(.*)""")]
    public void WhenTheOperatorUpdatesTheNotesTo(string notes)
    {
        var result = tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, notes);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("the operator updates the notes to null")]
    public void WhenTheOperatorUpdatesTheNotesToNull()
    {
        var result = tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, null);
        result.IsSuccess.ShouldBeTrue();
    }

    [When("the operator tries to update the notes to a string longer than (.*) characters")]
    public void WhenTheOperatorTriesToUpdateTheNotesToAStringLongerThanCharacters(int maxLength)
    {
        var longNotes = new string('A', maxLength + 1);
        var result = tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, longNotes);
        bookingContext.BookingOperationResult = result;
    }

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
    public void WhenTheOperatorAttemptsToRemoveTheBooking()
    {
        var result = tourContext.Tour.RemoveBooking(bookingContext.Booking.Id);
        bookingContext.BookingOperationResult = result;
    }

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
        result.IsSuccess.ShouldBeTrue();
        bookingContext.BookingOperationResult = result;
    }

    [Then("the removal should fail")]
    public void ThenTheRemovalShouldFail()
    {
        bookingContext.BookingOperationResult.ShouldNotBeNull();
        bookingContext.BookingOperationResult.Value.IsSuccess.ShouldBeFalse();
    }

    [Then("the operation should fail")]
    public void ThenTheOperationShouldFail()
    {
        ThenTheRemovalShouldFail();
    }

    [Then("the booking should be removed successfully")]
    public void ThenTheBookingShouldBeRemovedSuccessfully()
    {
        bookingContext.BookingOperationResult.ShouldNotBeNull();
        bookingContext.BookingOperationResult.Value.IsSuccess.ShouldBeTrue();
    }

    [Then("the booking should count as {int} participant")]
    [Then("the booking should count as {int} participants")]
    public void ThenTheBookingShouldCountAsParticipants(int participantCount)
    {
        bookingContext.Booking.ParticipantCount.ShouldBe(participantCount);
    }
}
