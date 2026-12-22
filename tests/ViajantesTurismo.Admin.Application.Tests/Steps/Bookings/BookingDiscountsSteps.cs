using ViajantesTurismo.Admin.Contracts.Application;

using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public class BookingDiscountsSteps(TourContext tourContext, BookingContext bookingContext)
{
    private const string PromotionReason = "Seasonal promotion";

    [Given(@"a tour exists with base price (\d+), single room supplement (\d+), regular bike price (\d+), and e-bike price (\d+)")]
    public void GivenATourExistsWithPricing(decimal basePrice, decimal singleRoomSupplement, decimal regularBikePrice, decimal eBikePrice) => tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(
        Pricing: new TourPricingOptions(basePrice, singleRoomSupplement, regularBikePrice, eBikePrice)));

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and no discount")]
    public void WhenICreateABookingWithNoDiscount(int principalCustomerId) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(ContextHelpers.CustomerGuid(principalCustomerId)));

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and (\d+(?:\.\d+)?)% discount")]
    public void WhenICreateABookingWithPercentageDiscount(int principalCustomerId, decimal discountPercentage) => bookingContext.BookingCreationResult = tourContext.AddBooking(Percentage(principalCustomerId, discountPercentage));

    [When(@"I create a booking with principal customer (\d+), regular bike, double room, and (\d+) absolute discount")]
    public void WhenICreateABookingWithAbsoluteDiscount(int principalCustomerId, decimal discountAmount) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(
        ContextHelpers.CustomerGuid(principalCustomerId), room: RoomType.SingleOccupancy, discount: DiscountType.Absolute, discountAmount: discountAmount, reason: PromotionReason));

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, (\d+)% discount, and reason ""(.*)""")]
    public void WhenICreateABookingWithDiscountAndReason(int principalCustomerId, decimal discountPercentage, string reason) => bookingContext.BookingCreationResult = tourContext.AddBooking(Percentage(principalCustomerId, discountPercentage, reason));

    [When(@"I create a booking with principal customer (\d+) regular bike, companion customer (\d+) e-bike, double room, and (\d+)% discount")]
    public void WhenICreateABookingWithCompanionAndDiscount(int principalCustomerId, int companionCustomerId, decimal discountPercentage) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(
        ContextHelpers.CustomerGuid(principalCustomerId),
        companionId: ContextHelpers.CustomerGuid(companionCustomerId),
        companionBike: BikeType.EBike,
        discount: DiscountType.Percentage,
        discountAmount: discountPercentage,
        reason: PromotionReason));

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and -(\d+)% discount")]
    public void WhenICreateABookingWithNegativeDiscount(int principalCustomerId, decimal discountPercentage) => bookingContext.BookingCreationResult = tourContext.AddBooking(Percentage(principalCustomerId, -discountPercentage));

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and (\d+) absolute discount")]
    public void WhenICreateABookingWithInvalidAbsoluteDiscount(int principalCustomerId, decimal discountAmount) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(
        ContextHelpers.CustomerGuid(principalCustomerId), discount: DiscountType.Absolute, discountAmount: discountAmount, reason: PromotionReason));

    [When(@"I create a booking with base price (\d+), room cost (\d+), principal bike (\d+), companion bike (\d+), and (\d+)% discount")]
    public void WhenICreateABookingWithSpecificPricing(decimal basePrice, decimal roomCost, decimal bike1, decimal bike2, decimal discount)
    {
        var pricing = tourContext.Tour.Pricing;
        pricing.BasePrice.ShouldBe(basePrice);
        pricing.RegularBikePrice.ShouldBe(bike1);

        var result = tourContext.AddBooking(BookingRequests.For(
            companionId: bike2 > 0 ? Guid.CreateVersion7() : null,
            companionBike: bike2 > 0 ? BikeType.EBike : null,
            discount: DiscountType.Percentage,
            discountAmount: discount,
            reason: PromotionReason));

        bookingContext.BookingCreationResult = result;
        var booking = result.ShouldBeSuccess();
        booking.RoomAdditionalCost.ShouldBe(roomCost);
        booking.PrincipalCustomer.BikePrice.ShouldBe(bike1);
        (booking.CompanionCustomer?.BikePrice ?? 0m).ShouldBe(bike2);
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, (\d+)% discount, and no reason")]
    public void WhenICreateABookingWithDiscountButNoReason(int principalCustomerId, decimal discountPercentage) => bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(
        ContextHelpers.CustomerGuid(principalCustomerId), discount: DiscountType.Percentage, discountAmount: discountPercentage));

    [Then(@"the booking total price should be approximately (\d+\.\d+)")]
    public void ThenTheBookingTotalPriceShouldBeApproximately(decimal expectedPrice)
    {
        var booking = bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess();
        (Math.Abs(booking.TotalPrice - expectedPrice) < 0.1m).ShouldBeTrue($"Expected approximately {expectedPrice}, but got {booking.TotalPrice}");
    }

    [Then(@"the booking should have discount reason ""(.*)""")]
    public void ThenTheBookingShouldHaveDiscountReason(string expectedReason) => bookingContext.BookingCreationResult.ShouldNotBeNull().ShouldBeSuccess().Discount.ShouldNotBeNull().Reason.ShouldBe(expectedReason);

    [Then(@"the booking should fail with error containing ""(.*)""")]
    public void ThenTheBookingShouldFailWithErrorContaining(string expectedErrorText) => bookingContext.BookingCreationResult.ShouldHaveFailed().Detail.ShouldContain(expectedErrorText, StringComparison.OrdinalIgnoreCase);

    [When(@"I attempt to apply a (-?\d+(?:\.\d+)?)% discount to a booking")]
    public void WhenIAttemptToApplyPercentageDiscount(decimal discountPercentage)
    {
        WhenICreateABookingWithPercentageDiscount(1, discountPercentage);
    }

    [When(@"I attempt to apply a (\d+) absolute discount to a (\d+) booking")]
    public void WhenIAttemptToApplyAbsoluteDiscountToBooking(decimal discountAmount, decimal bookingAmount)
    {
        var pricing = tourContext.Tour.Pricing;
        (pricing.BasePrice + pricing.RegularBikePrice).ShouldBe(bookingAmount);
        WhenICreateABookingWithInvalidAbsoluteDiscount(1, discountAmount);
    }

    [Then("I should be informed that the final price must be greater than zero")]
    public void ThenIShouldBeInformedThatTheFinalPriceMustBeGreaterThanZero()
    {
        ThenTheBookingShouldFailWithErrorContaining("final price");
    }

    [Then("I should be informed that discounts cannot be negative")]
    public void ThenIShouldBeInformedThatDiscountsCannotBeNegative()
    {
        ThenTheBookingShouldFailWithErrorContaining("negative");
    }

    [Then("I should be informed that the discount cannot exceed the subtotal")]
    public void ThenIShouldBeInformedThatTheDiscountCannotExceedTheSubtotal()
    {
        ThenTheBookingShouldFailWithErrorContaining("exceed");
    }

    [Then(@"I should be informed that percentage discounts cannot exceed (\d+)%")]
    public void ThenIShouldBeInformedThatPercentageDiscountsCannotExceed(int maxPercentage)
    {
        ThenTheBookingShouldFailWithErrorContaining("percentage");

        var atLimit = tourContext.AddBooking(Percentage(1, maxPercentage));
        atLimit.ErrorDetails.ShouldNotBeNull().Detail.ShouldNotContain("maximum allowed", StringComparison.OrdinalIgnoreCase);
        var overLimit = tourContext.AddBooking(Percentage(1, maxPercentage + 1));
        overLimit.ErrorDetails.ShouldNotBeNull().Detail.ShouldContain("maximum allowed", StringComparison.OrdinalIgnoreCase);
    }

    [When("I create a booking with principal customer 1, regular bike, single room, 15% discount, and a very long reason")]
    public void WhenICreateABookingWithLongReason()
    {
        var longReason = new string('a', ContractConstants.MaxDiscountReasonLength + 1);
        WhenICreateABookingWithDiscountAndReason(1, 15m, longReason);
    }

    [Then("I should be informed that the discount reason is required")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsRequired() => bookingContext.BookingCreationResult.ShouldHaveFailed().ShouldHaveInvalidField("reason")
        .ShouldHaveSingleItem()
        .ShouldBe("Reason is required when a discount is applied.");

    [Then("I should be informed that the discount reason is too short")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsTooShort() => ThenTheBookingShouldFailWithErrorContaining("Reason must be at least");

    [Then("I should be informed that the discount reason is too long")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsTooLong() => ThenTheBookingShouldFailWithErrorContaining("Reason cannot exceed");

    private static TourBookingRequest Percentage(int principalCustomerId, decimal percentage, string reason = PromotionReason) =>
        BookingRequests.For(
            ContextHelpers.CustomerGuid(principalCustomerId),
            discount: DiscountType.Percentage,
            discountAmount: percentage,
            reason: reason);
}
