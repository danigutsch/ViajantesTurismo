using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public sealed class BookingValidationSteps(
    BookingContext bookingContext,
    TourContext tourContext,
    CustomerContext customerContext)
{
    [When("I try to add a booking to tour with invalid room type (.*)")]
    public void WhenITryToAddABookingToTourWithInvalidRoomType(int invalidRoomType) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(room: (RoomType)invalidRoomType));

    [When(@"I try to update the booking notes with (\d+) characters through the tour")]
    public void WhenITryToUpdateTheBookingNotesWithDCharactersThroughTheTour(int characterCount) => bookingContext.BookingOperationResult = tourContext.Tour.UpdateBookingNotes(bookingContext.Booking.Id, new string('A', characterCount));

    [Then("the booking update should fail with validation error")]
    public void ThenTheBookingUpdateShouldFailWithValidationError()
    {
        var result = bookingContext.BookingOperationResult.ShouldNotBeNull();
        result.IsSuccess.ShouldBeFalse();
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Then("the booking should be created successfully")]
    public void ThenTheBookingShouldBeCreatedSuccessfully() => bookingContext.Booking = bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then(@"the error message should contain ""(.*)""")]
    public void ThenTheErrorMessageShouldContain(string expectedMessage)
    {
        var errorDetails = bookingContext switch
        {
            { BookingCreationResult: { } creation } => creation.ErrorDetails,
            { BookingOperationResult: { } operation } => operation.ErrorDetails,
            { BookingCustomerResult: { } customer } => customer.ErrorDetails,
            _ when tourContext.DeleteResult is { } deletion => deletion.ErrorDetails,
            _ when tourContext.UpdateResult is { } update => update.ErrorDetails,
            _ => customerContext.CommandResult?.ErrorDetails
        };

        errorDetails.ShouldNotBeNull().ShouldMention(expectedMessage);
    }

    [Then("the booking notes should be updated successfully")]
    public void ThenTheBookingNotesShouldBeUpdatedSuccessfully() => bookingContext.BookingOperationResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then("the booking notes should be null or empty")]
    public void ThenTheBookingNotesShouldBeNullOrEmpty()
    {
        string.IsNullOrWhiteSpace(bookingContext.Booking.Notes).ShouldBeTrue();
    }

    [Then(@"I should be informed that (.+) cannot exceed (\d+) characters")]
    public void ThenIShouldBeInformedThatFieldCannotExceedCharacters(string fieldName, int maxLength)
    {
        var error = bookingContext.BookingCreationResult.HasValue
            ? bookingContext.BookingCreationResult.ShouldHaveFailed()
            : bookingContext.BookingOperationResult.ShouldHaveFailed();

        error.ShouldHaveInvalidNamedField(fieldName).ShouldStateLimit(maxLength);
    }

    [When(@"I attempt to create a booking with base price (-?\d+)")]
    public void WhenIAttemptToCreateABookingWithBasePrice(decimal basePrice) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(basePrice);

    [When(@"I attempt to create a booking with base price (-?\d+) and room cost (-?\d+)")]
    public void WhenIAttemptToCreateABookingWithBasePriceAndRoomCost(decimal basePrice, decimal roomCost) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(basePrice, RoomType.DoubleOccupancy, roomCost);

    [When(@"I attempt to create a booking with invalid room type (-?\d+)")]
    public void WhenIAttemptToCreateABookingWithInvalidRoomType(int invalidRoomType) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(2000m, room: (RoomType)invalidRoomType);

    [When(@"I attempt to create a booking with notes of (\d+) characters")]
    public void WhenIAttemptToCreateABookingWithNotesOfCharacters(int characterCount) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(notes: new string('x', characterCount));

    [Then("I should be informed that the room type is invalid")]
    public void ThenIShouldBeInformedThatTheRoomTypeIsInvalid() => bookingContext.BookingCreationResult.ShouldHaveFailed().Detail.ShouldContain("room", StringComparison.OrdinalIgnoreCase);

    [Then("I should not be able to create the booking")]
    [Then("I should be informed that the cost exceeds our maximum rate")]
    [Then("I should be informed that the base price must be positive")]
    [Then("I should be informed that room costs must be non-negative")]
    [Then("the booking creation should fail")]
    public void ThenIShouldNotBeAbleToCreateTheBooking() => bookingContext.BookingCreationResult.ShouldHaveFailed();
}
