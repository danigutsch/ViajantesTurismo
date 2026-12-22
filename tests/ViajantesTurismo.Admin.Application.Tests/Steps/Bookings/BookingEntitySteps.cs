using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public sealed class BookingEntitySteps(BookingContext bookingContext)
{
    [When(@"I create a booking with base price (.*), room type ""(.*)"", room cost (.*), and regular bike (.*) for principal")]
    public void WhenICreateABookingWithBasePriceRoomTypeRoomCostAndRegularBikeForPrincipal(decimal basePrice, string roomType, decimal roomCost, decimal bikePrice) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(
        basePrice, Enum.Parse<RoomType>(roomType), roomCost, BookingStepDataFactory.CreatePrincipalCustomer(bikePrice));

    [When(@"I create a booking with base price (.*), room type ""(.*)"", room cost (.*), regular bike (.*) for principal, and eBike (.*) for companion")]
    public void WhenICreateABookingWithBasePriceRoomTypeRoomCostRegularBikeForPrincipalAndEBikeForCompanion(decimal basePrice, string roomType, decimal roomCost, decimal principalBikePrice,
        decimal companionBikePrice) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(
        basePrice,
        Enum.Parse<RoomType>(roomType),
        roomCost,
        BookingStepDataFactory.CreatePrincipalCustomer(principalBikePrice),
        BookingStepDataFactory.CreateCompanionCustomer(companionBikePrice));

    [When("I try to create a booking with base price (.*)")]
    public void WhenITryToCreateABookingWithBasePrice(decimal basePrice) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(basePrice);

    [When("I try to create a booking with base price (.*) and room cost (.*)")]
    public void WhenITryToCreateABookingWithBasePriceAndRoomCost(decimal basePrice, decimal roomCost) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(basePrice, RoomType.DoubleOccupancy, roomCost);

    [When("I try to create a booking with notes of (.*) characters")]
    [When("I create a booking with notes of (.*) characters")]
    public void WhenITryToCreateABookingWithNotesOfCharacters(int length) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(notes: new string('x', length));

    [When(@"I create a booking with notes ""(.*)""")]
    public void WhenICreateABookingWithNotes(string notes) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(notes: notes);

    [When(@"I try to create a booking with invalid room type (-?\d+)")]
    public void WhenITryToCreateABookingWithInvalidRoomTypeD(int invalidRoomType) => bookingContext.BookingCreationResult = BookingStepDataFactory.Create(room: (RoomType)invalidRoomType);

    [Then(@"the booking should have room type ""(.*)""")]
    public void ThenTheBookingShouldHaveRoomType(string expectedRoomType)
    {
        var type = Enum.Parse<RoomType>(expectedRoomType);
        bookingContext.Booking.RoomType.ShouldBe(type);
    }

    [Then(@"the booking update should fail with validation error for ""(.*)""")]
    public void ThenTheBookingUpdateShouldFailWithValidationErrorFor(string fieldName)
    {
        var result = bookingContext.BookingOperationResult.ShouldNotBeNull();
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ShouldHaveFailed().ShouldHaveInvalidField(fieldName);
    }

    [Then("the booking total price should be (.*)")]
    public void ThenTheBookingTotalPriceShouldBe(decimal expectedPrice)
    {
        bookingContext.Booking.TotalPrice.ShouldBe(expectedPrice);
    }

    [Then(@"the error should be for field ""(.*)""")]
    public void ThenTheErrorShouldBeForField(string fieldName)
    {
        var (status, error) = bookingContext switch
        {
            { BookingCreationResult: { } creation } => (creation.Status, creation.ShouldHaveFailed()),
            { BookingOperationResult: { } operation } => (operation.Status, operation.ShouldHaveFailed()),
            _ => (bookingContext.BookingCustomerResult.ShouldNotBeNull().Status, bookingContext.BookingCustomerResult.ShouldHaveFailed())
        };

        status.ShouldBe(ResultStatus.Invalid);
        error.ShouldHaveInvalidField(fieldName);
    }
}
