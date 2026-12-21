using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public class CompanionBookingsSteps(TourContext tourContext, BookingContext bookingContext)
{
    [Given("a principal customer exists")]
    [Given("a companion customer exists")]
    public static void GivenAPrincipalCustomerExists()
    {
        // WHY: Customers are identified by id alone in these scenarios; the domain does not look them up.
    }

    [When(
        @"I add a booking with principal customer (\d+) on regular bike and companion customer (\d+) on regular bike in double room")]
    public void WhenIAddABookingWithPrincipalCustomerDOnRegularBikeAndCompanionCustomerDOnRegularBikeInDoubleRoom(int principalId, int companionId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), companionId: ContextHelpers.CustomerGuid(companionId), companionBike: BikeType.Regular));

    [When(@"I add a booking with principal customer (\d+) on regular bike and companion customer (\d+) on e-bike in double room")]
    public void WhenIAddABookingWithPrincipalCustomerDOnRegularBikeAndCompanionCustomerDOnEBikeInDoubleRoom(int principalId, int companionId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), companionId: ContextHelpers.CustomerGuid(companionId), companionBike: BikeType.EBike));

    [When(@"I add a booking with principal customer (\d+) on e-bike and companion customer (\d+) on e-bike in double room")]
    public void WhenIAddABookingWithPrincipalCustomerDOnEBikeAndCompanionCustomerDOnEBikeInDoubleRoom(int principalId, int companionId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), BikeType.EBike, companionId: ContextHelpers.CustomerGuid(companionId), companionBike: BikeType.EBike));

    [When(@"I add a booking with principal customer (\d+) on regular bike without companion in single room")]
    public void WhenIAddABookingWithPrincipalCustomerDOnRegularBikeWithoutCompanionInSingleRoom(int principalId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), room: RoomType.SingleOccupancy));

    [When(@"I add a booking with principal customer (\d+) on regular bike and companion customer (\d+) with no bike type in double room")]
    public void WhenIAddABookingWithPrincipalCustomerDOnRegularBikeAndCompanionCustomerDWithNoBikeTypeInDoubleRoom(int principalId, int companionId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), companionId: ContextHelpers.CustomerGuid(companionId)));

    [When(@"I add a booking with principal customer (\d+) with no bike type without companion in single room")]
    public void WhenIAddABookingWithPrincipalCustomerDWithNoBikeTypeWithoutCompanionInSingleRoom(int principalId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalId), BikeType.None, RoomType.SingleOccupancy));

    [Then("the booking should have a companion customer")]
    public void ThenTheBookingShouldHaveACompanionCustomer() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().CompanionCustomer.ShouldNotBeNull();

    [Then("the booking should not have a companion customer")]
    public void ThenTheBookingShouldNotHaveACompanionCustomer() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().CompanionCustomer.ShouldBeNull();

    [Then("the booking should include companion bike price")]
    public void ThenTheBookingShouldIncludeCompanionBikePrice() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().CompanionCustomer.ShouldNotBeNull().BikePrice.ShouldBe(tourContext.Tour.Pricing.RegularBikePrice);

    [Then("the booking should include principal regular bike price")]
    [Then("the booking should include principal bike price")]
    public void ThenTheBookingShouldIncludePrincipalRegularBikePrice() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().PrincipalCustomer.BikePrice.ShouldBe(tourContext.Tour.Pricing.RegularBikePrice);

    [Then("the booking should include companion e-bike price")]
    public void ThenTheBookingShouldIncludeCompanionEBikePrice() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().CompanionCustomer.ShouldNotBeNull().BikePrice.ShouldBe(tourContext.Tour.Pricing.EBikePrice);

    [Then("both customers should have e-bike pricing")]
    public void ThenBothCustomersShouldHaveEBikePricing()
    {
        var booking = bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess();
        booking.PrincipalCustomer.BikePrice.ShouldBe(tourContext.Tour.Pricing.EBikePrice);
        booking.CompanionCustomer.ShouldNotBeNull().BikePrice.ShouldBe(tourContext.Tour.Pricing.EBikePrice);
    }

    [Then("the booking should include single room supplement")]
    public void ThenTheBookingShouldIncludeSingleRoomSupplement() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().RoomAdditionalCost.ShouldBe(tourContext.Tour.Pricing.SingleRoomSupplementPrice);

    [Then("the booking should not include single room supplement")]
    public void ThenTheBookingShouldNotIncludeSingleRoomSupplement() => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().RoomAdditionalCost.ShouldBe(0m);
}
