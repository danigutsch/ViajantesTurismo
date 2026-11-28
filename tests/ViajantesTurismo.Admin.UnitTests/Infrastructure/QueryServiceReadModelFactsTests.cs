using SharedKernel.Testing;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing.Behavior;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure;

[Trait(TestTraitNames.CategoryName, TestTraits.PersistenceCategory)]
public sealed class QueryServiceReadModelFactsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [TestScope(TestScope.Component)]
    public async Task Booking_detail_keeps_its_strict_read_when_a_customer_is_missing(bool missingCompanion)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = missingCompanion
            ? await scenario.AddTourWithDoubleBooking(tour, persistCompanion: false, ct)
            : await scenario.AddTourWithSingleBooking(tour, persistCustomer: false, ct);
        var id = missingCompanion
            ? booking.CompanionCustomer.ShouldNotBeNull().CustomerId
            : booking.PrincipalCustomer.CustomerId;
        var label = missingCompanion ? "Companion customer" : "Customer";
        Func<Task> read = () => scenario.QueryService.GetBookingById(booking.Id, ct);

        // Act
        var failure = await read.ShouldThrow<InvalidOperationException>();

        // Assert
        failure.Message.ShouldBe($"{label} {id} not found for booking {booking.Id}");
    }

    [Fact]
    public async Task Historical_overdiscounted_bookings_remain_readable_without_clamping_the_stored_total()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour(new TourOptions(Pricing: new TourPricingOptions(BasePrice: 100, RegularBikePrice: 20)));
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);
        tour.UpdateBookingDiscount(booking.Id, DiscountType.Absolute, 119, "Historical discount evidence").IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);
        await scenario.PersistHistoricalBookingBasePrice(booking, 1, ct);

        // Act
        var dto = await scenario.QueryService.GetBookingById(booking.Id, ct);

        // Assert
        booking.Subtotal.ShouldBe(21m);
        dto.ShouldNotBeNull().TotalPrice.ShouldBe(-98m);
        dto.DiscountAmount.ShouldBe(119m);
    }

    [Fact]
    public async Task Tour_read_model_carries_the_domain_capacity_facts()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour(new TourOptions(Capacity: new TourCapacityOptions(2, 3)));
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);

        // Act
        var dto = await scenario.QueryService.GetTourById(tour.Id, ct);

        // Assert
        dto.ShouldNotBeNull();
        dto.AvailableSpots.ShouldBe(tour.AvailableSpots);
        dto.IsFullyBooked.ShouldBe(tour.IsFullyBooked);
        dto.IsAtMinimumCapacity.ShouldBe(tour.IsAtMinimumCapacity);
        dto.AvailableSpots.ShouldBe(2);
        dto.IsFullyBooked.ShouldBeFalse();
        dto.IsAtMinimumCapacity.ShouldBeFalse();
    }

    [Fact]
    public async Task Tour_list_read_model_reports_a_fully_booked_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour(new TourOptions(Capacity: new TourCapacityOptions(1, 1)));
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);

        // Act
        var tours = await scenario.QueryService.GetTourPage(page: null, TourPageSort.Default, descending: false, ct);

        // Assert
        var dto = tours.Items.ShouldHaveSingleItem();
        dto.IsFullyBooked.ShouldBeTrue();
        dto.IsAtMinimumCapacity.ShouldBeTrue();
        dto.AvailableSpots.ShouldBe(0);
    }

    [Fact]
    public async Task Booking_read_model_reports_that_a_cancelled_booking_cannot_modify_booked_services()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);
        tour.CancelBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);

        // Act
        var dto = await scenario.QueryService.GetBookingById(booking.Id, ct);

        // Assert
        dto.ShouldNotBeNull();
        dto.CanModifyBookedServices.ShouldBeFalse();
        dto.CanBeConfirmed.ShouldBeFalse();
        dto.CanBeCompleted.ShouldBeFalse();
        dto.CanBeCancelled.ShouldBeFalse();
    }

    [Fact]
    public async Task Booking_read_models_carry_the_domain_status_transition_facts()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);
        tour.ConfirmBooking(booking.Id).IsSuccess.ShouldBeTrue();
        await scenario.Save(ct);

        // Act
        var byId = await scenario.QueryService.GetBookingById(booking.Id, ct);
        var byTour = await scenario.QueryService.GetTourBookingPage(tour.Id, page: null, BookingPageSort.Default, descending: false, ct);
        var byCustomer = await scenario.QueryService.GetCustomerBookingPage(booking.PrincipalCustomer.CustomerId, page: null, BookingPageSort.Default, descending: false, ct);
        var all = await scenario.QueryService.GetBookingPage(page: null, BookingPageSort.Default, descending: false, ct);

        // Assert
        byId.ShouldNotBeNull();
        GetBookingDto[] dtos = [byId, byTour.Items.ShouldHaveSingleItem(), byCustomer.Items.ShouldHaveSingleItem(), all.Items.ShouldHaveSingleItem()];
        foreach (var dto in dtos)
        {
            dto.CanBeConfirmed.ShouldBe(booking.CanBeConfirmed);
            dto.CanBeCompleted.ShouldBe(booking.CanBeCompleted);
            dto.CanBeCancelled.ShouldBe(booking.CanBeCancelled);
            dto.CanBeRemoved.ShouldBe(booking.CanBeRemoved);
        }
    }

    [Fact]
    public async Task Booking_list_read_models_report_that_a_pending_booking_can_modify_booked_services()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = QueryServiceReadModelScenario.Create();
        var tour = EntityBuilders.BuildTour();
        var booking = await scenario.AddTourWithSingleBooking(tour, ct);

        // Act
        var byTour = await scenario.QueryService.GetTourBookingPage(tour.Id, page: null, BookingPageSort.Default, descending: false, ct);
        var byCustomer = await scenario.QueryService.GetCustomerBookingPage(booking.PrincipalCustomer.CustomerId, page: null, BookingPageSort.Default, descending: false, ct);
        var all = await scenario.QueryService.GetBookingPage(page: null, BookingPageSort.Default, descending: false, ct);

        // Assert
        byTour.Items.ShouldHaveSingleItem().CanModifyBookedServices.ShouldBeTrue();
        byCustomer.Items.ShouldHaveSingleItem().CanModifyBookedServices.ShouldBeTrue();
        all.Items.ShouldHaveSingleItem().CanModifyBookedServices.ShouldBeTrue();
    }
}
