using SharedKernel.BuildingBlocks;
using ViajantesTurismo.Admin.Contracts.Application;

using ViajantesTurismo.Admin.Domain.Shared;

namespace ViajantesTurismo.Admin.Application.Tests.Steps.Bookings;

[Binding]
public class BookingDiscountsSteps(TourContext tourContext, BookingContext bookingContext)
{
    private const string PromotionReason = "Seasonal promotion";

    [Given(@"a tour exists with base price (\d+), single room supplement (\d+), regular bike price (\d+), and e-bike price (\d+)")]
    public void GivenATourExistsWithPricing(decimal basePrice, decimal singleRoomSupplement, decimal regularBikePrice, decimal eBikePrice)
    {
        tourContext.Tour = Tour.Create(Guid.CreateVersion7(), new TourDefinition(
            "TEST2024",
            "Test Tour",
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(1)),
            DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime.AddMonths(1).AddDays(7)),
            basePrice,
            singleRoomSupplement,
            regularBikePrice,
            eBikePrice,
            Currency.Usd,
            4,
            12,
            ["Hotel", "Breakfast"])).Value;
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and no discount")]
    public void WhenICreateABookingWithNoDiscount(int principalCustomerId)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.None), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and (\d+(?:\.\d+)?)% discount")]
    public void WhenICreateABookingWithPercentageDiscount(int principalCustomerId, decimal discountPercentage)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            discountAmount: discountPercentage,
            discountReason: PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, double room, and (\d+) absolute discount")]
    public void WhenICreateABookingWithAbsoluteDiscount(int principalCustomerId, decimal discountAmount)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.SingleOccupancy,
            DiscountType.Absolute,
            discountAmount: discountAmount,
            discountReason: PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, (\d+)% discount, and reason ""(.*)""")]
    public void WhenICreateABookingWithDiscountAndReason(int principalCustomerId, decimal discountPercentage, string reason)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            discountAmount: discountPercentage,
            discountReason: reason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [When(@"I create a booking with principal customer (\d+) regular bike, companion customer (\d+) e-bike, double room, and (\d+)% discount")]
    public void WhenICreateABookingWithCompanionAndDiscount(int principalCustomerId, int companionCustomerId, decimal discountPercentage)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            ContextHelpers.CustomerGuid(companionCustomerId),
            BikeType.EBike,
            discountPercentage,
            PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }


    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and -(\d+)% discount")]
    public void WhenICreateABookingWithNegativeDiscount(int principalCustomerId, decimal discountPercentage)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            discountAmount: -discountPercentage,
            discountReason: PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, and (\d+) absolute discount")]
    public void WhenICreateABookingWithInvalidAbsoluteDiscount(int principalCustomerId, decimal discountAmount)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Absolute,
            discountAmount: discountAmount,
            discountReason: PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }


    [When(@"I create a booking with base price (\d+), room cost (\d+), principal bike (\d+), companion bike (\d+), and (\d+)% discount")]
    public void WhenICreateABookingWithSpecificPricing(decimal basePrice, decimal roomCost, decimal bike1, decimal bike2, decimal discount)
    {
        const RoomType roomType = RoomType.DoubleOccupancy;
        var pricing = tourContext.Tour.Pricing;
        pricing.BasePrice.ShouldBe(basePrice);
        pricing.RegularBikePrice.ShouldBe(bike1);
        var companionId = bike2 > 0 ? (Guid?)Guid.CreateVersion7() : null;
        var companionBikeType = bike2 > 0 ? (BikeType?)BikeType.EBike : null;

        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            Guid.CreateVersion7(),
            BikeType.Regular,
            roomType,
            DiscountType.Percentage,
            companionId,
            companionBikeType,
            discount,
            PromotionReason), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
        result.IsSuccess.ShouldBeTrue();
        result.Value.RoomAdditionalCost.ShouldBe(roomCost);
        result.Value.PrincipalCustomer.BikePrice.ShouldBe(bike1);
        (result.Value.CompanionCustomer?.BikePrice ?? 0m).ShouldBe(bike2);
    }

    [When(@"I create a booking with principal customer (\d+), regular bike, single room, (\d+)% discount, and no reason")]
    public void WhenICreateABookingWithDiscountButNoReason(int principalCustomerId, decimal discountPercentage)
    {
        var result = tourContext.Tour.AddBooking(Guid.CreateVersion7(), new TourBookingRequest(
            ContextHelpers.CustomerGuid(principalCustomerId),
            BikeType.Regular,
            RoomType.DoubleOccupancy,
            DiscountType.Percentage,
            discountAmount: discountPercentage), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        bookingContext.BookingCreationResult = result;
    }

    [Then(@"the booking total price should be approximately (\d+\.\d+)")]
    public void ThenTheBookingTotalPriceShouldBeApproximately(decimal expectedPrice)
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsSuccess.ShouldBeTrue();
        var booking = bookingContext.BookingCreationResult.Value.Value;
        var assertionTarget1 = Math.Abs(booking.TotalPrice - expectedPrice) < 0.1m;
        assertionTarget1.ShouldBeTrue($"Expected approximately {expectedPrice}, but got {booking.TotalPrice}");
    }

    [Then(@"the booking should have discount reason ""(.*)""")]
    public void ThenTheBookingShouldHaveDiscountReason(string expectedReason)
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsSuccess.ShouldBeTrue();
        var booking = bookingContext.BookingCreationResult.Value.Value;
        booking.Discount.ShouldNotBeNull();
        booking.Discount.Reason.ShouldBe(expectedReason);
    }

    [Then(@"the booking should fail with error containing ""(.*)""")]
    public void ThenTheBookingShouldFailWithErrorContaining(string expectedErrorText)
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsFailure.ShouldBeTrue();
        var errorDetails = bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull();
        errorDetails.Detail.ShouldContain(expectedErrorText, StringComparison.OrdinalIgnoreCase);
    }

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
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsFailure.ShouldBeTrue();
        var errorDetails = bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull();
        errorDetails.Detail.ShouldContain("percentage", StringComparison.OrdinalIgnoreCase);

        var original = bookingContext.BookingCreationResult;
        WhenICreateABookingWithPercentageDiscount(1, maxPercentage);
        bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull().Detail
            .ShouldNotContain("maximum allowed", StringComparison.OrdinalIgnoreCase);
        WhenICreateABookingWithPercentageDiscount(1, maxPercentage + 1);
        bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull().Detail
            .ShouldContain("maximum allowed", StringComparison.OrdinalIgnoreCase);
        bookingContext.BookingCreationResult = original;
    }

    [When("I create a booking with principal customer 1, regular bike, single room, 15% discount, and a very long reason")]
    public void WhenICreateABookingWithLongReason()
    {
        var longReason = new string('a', ContractConstants.MaxDiscountReasonLength + 1);
        WhenICreateABookingWithDiscountAndReason(1, 15m, longReason);
    }

    [Then("I should be informed that the discount reason is required")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsRequired()
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsFailure.ShouldBeTrue();
        var errorDetails = bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull();
        errorDetails.ValidationErrors.ShouldNotBeNull()["reason"]
            .ShouldHaveSingleItem()
            .ShouldBe("Reason is required when a discount is applied.");
    }

    [Then("I should be informed that the discount reason is too short")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsTooShort()
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsFailure.ShouldBeTrue();
        var errorDetails = bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull();
        errorDetails.Detail.ShouldContain("Reason must be at least", StringComparison.OrdinalIgnoreCase);
    }

    [Then("I should be informed that the discount reason is too long")]
    public void ThenIShouldBeInformedThatTheDiscountReasonIsTooLong()
    {
        bookingContext.BookingCreationResult.ShouldNotBeNull();
        bookingContext.BookingCreationResult.Value.IsFailure.ShouldBeTrue();
        var errorDetails = bookingContext.BookingCreationResult.Value.ErrorDetails.ShouldNotBeNull();
        errorDetails.Detail.ShouldContain("Reason cannot exceed", StringComparison.OrdinalIgnoreCase);
    }
}
