
namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public sealed class BookingSanitizationSteps(BookingContext bookingContext, TourContext tourContext)
{
    [When(@"I add a booking with notes ""(.*)""")]
    public void WhenIAddABookingWithNotes(string notes) => bookingContext.Booking = tourContext.AddBooking(BookingRequests.For(notes: notes)).ShouldBeSuccess();

    [When("I add a booking with notes exceeding 2000 characters")]
    public void WhenIAddABookingWithNotesExceedingCharacters()
    {
        var result = tourContext.AddBooking(BookingRequests.For(notes: new string('A', 2001)));
        if (result.IsSuccess)
        {
            bookingContext.Booking = result.Value;
        }
        else
        {
            bookingContext.BookingOperationResult = result.ToResult();
        }
    }

    [When("I add a booking with null notes")]
    public void WhenIAddABookingWithNullNotes() => bookingContext.Booking = tourContext.AddBooking(BookingRequests.For()).ShouldBeSuccess();

    [Then("the booking creation should fail with notes validation error")]
    public void ThenTheBookingCreationShouldFailWithNotesValidationError() => bookingContext.BookingOperationResult.ShouldHaveFailed().ShouldHaveInvalidField("notes");
}
