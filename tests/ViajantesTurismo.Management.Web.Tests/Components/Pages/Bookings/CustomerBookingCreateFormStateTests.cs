using System.Net;
using Microsoft.AspNetCore.Components;
using SharedKernel.HttpClients;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Components.Pages.Bookings;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class CustomerBookingCreateFormStateTests : BunitContext
{
    private const string PriceBreakdown = "Price Breakdown";
    private readonly FakeCustomersApiClient customersApi = new();
    private readonly FakeToursApiClient toursApi = new();
    private readonly RecordingUiFailureReporter failures = new();

    public CustomerBookingCreateFormStateTests()
    {
        Services.AddSingleton<ICustomersApiClient>(customersApi);
        Services.AddSingleton<IToursApiClient>(toursApi);
        Services.AddSingleton<SharedKernel.Blazor.IUiFailureReporter>(failures);
    }

    [Theory]
    [InlineData(10, 10, "Tour is fully booked (10 / 10)")]
    [InlineData(10, 9, "1 spot available (9 / 10 booked)")]
    [InlineData(10, 4, "6 spots available (4 / 10 booked)")]
    public void Selected_tour_capacity_is_described(int maxCustomers, int currentCustomers, string expected)
    {
        // Arrange
        var tour = BuildTourDto(maxCustomers: maxCustomers, currentCustomerCount: currentCustomers);
        toursApi.AddTour(tour);
        var model = new BookingFormModel { TourId = tour.Id };

        // Act
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(PriceBreakdown, StringComparison.Ordinal));

        // Assert
        cut.Markup.ShouldContain(expected, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DiscountTypeDto.Percentage, 10, true, true, false)]
    [InlineData(DiscountTypeDto.Absolute, 100, true, false, false)]
    [InlineData(DiscountTypeDto.Absolute, 999999, true, false, true)]
    [InlineData(DiscountTypeDto.Percentage, 100, true, true, true)]
    [InlineData(DiscountTypeDto.Percentage, 0, false, false, false)]
    [InlineData(DiscountTypeDto.None, 50, false, false, false)]
    public void Price_breakdown_reflects_the_discount(
        DiscountTypeDto discountType, int amount, bool showsDiscount, bool showsPercentage, bool warnsAboutTotal)
    {
        // Arrange
        var tour = BuildTourDto();
        toursApi.AddTour(tour);
        var model = new BookingFormModel { TourId = tour.Id, DiscountType = discountType, DiscountAmount = amount };

        // Act
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(PriceBreakdown, StringComparison.Ordinal));

        // Assert
        var discountRows = cut.FindAll("dt.text-danger");
        discountRows.Count.ShouldBe(showsDiscount ? 1 : 0);
        discountRows.Count(row => row.TextContent.Contains('%', StringComparison.Ordinal)).ShouldBe(showsPercentage ? 1 : 0);
        cut.FindAll(".alert-warning").Count.ShouldBe(warnsAboutTotal ? 1 : 0);
    }

    [Fact]
    public async Task Choosing_a_single_room_removes_the_companion()
    {
        // Arrange
        var model = new BookingFormModel { CompanionId = Guid.NewGuid(), CompanionBikeType = BikeTypeDto.EBike };
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        var companionFieldsBefore = cut.FindAll("#companionId, #companionBikeType").Count;

        // Act
        await cut.Find("#bookingRoomType").ChangeAsync(new ChangeEventArgs { Value = nameof(RoomTypeDto.SingleOccupancy) });

        // Assert
        companionFieldsBefore.ShouldBe(2);
        model.CompanionId.ShouldBeNull();
        model.CompanionBikeType.ShouldBeNull();
        cut.FindAll("#companionId, #companionBikeType").ShouldBeEmpty();
        cut.Markup.ShouldContain("Single Occupancy - No companion selected", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Returning_to_a_double_room_keeps_the_other_choices()
    {
        // Arrange
        var model = new BookingFormModel { RoomType = RoomTypeDto.SingleOccupancy, PrincipalBikeType = BikeTypeDto.EBike };
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));

        // Act
        await cut.Find("#bookingRoomType").ChangeAsync(new ChangeEventArgs { Value = nameof(RoomTypeDto.DoubleOccupancy) });

        // Assert
        model.RoomType.ShouldBe(RoomTypeDto.DoubleOccupancy);
        model.PrincipalBikeType.ShouldBe(BikeTypeDto.EBike);
        cut.FindAll("#companionId").Count.ShouldBe(1);
        cut.Markup.ShouldNotContain("Single Occupancy - No companion selected", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Choosing_a_companion_prefills_their_bike()
    {
        // Arrange
        var companion = BuildCustomerDto(firstName: "Companion", lastName: "Rider", bikeType: BikeTypeDto.EBike);
        customersApi.AddCustomer(companion);
        var model = new BookingFormModel();
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters
            .Add(form => form.Model, model)
            .Add(form => form.CurrentCustomerId, Guid.NewGuid()));
        cut.WaitForAssertion(() => cut.FindAll("#companionId option").Count.ShouldBe(2));

        // Act
        await cut.Find("#companionId").ChangeAsync(new ChangeEventArgs { Value = companion.Id.ToString() });

        // Assert
        model.CompanionId.ShouldBe(companion.Id);
        model.CompanionBikeType.ShouldBe(BikeTypeDto.EBike);
        cut.Find("#companionBikeType").GetAttribute("value").ShouldBe(nameof(BikeTypeDto.EBike));
    }

    [Fact]
    public void A_tour_read_that_throws_is_reported_without_its_details()
    {
        // Arrange
        var tourId = Guid.NewGuid();
        toursApi.SetGetTourByIdException(new InvalidOperationException("tour storage host leaked"));
        var model = new BookingFormModel { TourId = tourId };

        // Act
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.Find("div.alert-danger[role='alert']"));

        // Assert
        var alert = cut.Find("div.alert-danger[role='alert']");
        alert.TextContent.ShouldContain("The selected tour could not be loaded.", StringComparison.Ordinal);
        alert.TextContent.ShouldNotContain("tour storage host leaked", StringComparison.Ordinal);
        failures.Reports.ShouldBe([(nameof(InvalidOperationException), "bookings.create.load-tour")]);
        cut.Find("button[type='submit']").HasAttribute("disabled").ShouldBeTrue();
    }

    [Theory]
    [InlineData(HttpOutcomeKind.NotFound, HttpStatusCode.NotFound, "The selected tour is no longer available.")]
    [InlineData(HttpOutcomeKind.Forbidden, HttpStatusCode.Forbidden, "The selected tour could not be loaded.")]
    [InlineData(HttpOutcomeKind.TimedOut, HttpStatusCode.GatewayTimeout, "The selected tour could not be loaded.")]
    public void A_refused_tour_read_explains_what_happened(HttpOutcomeKind kind, HttpStatusCode status, string expected)
    {
        // Arrange
        toursApi.SetGetTourByIdOutcome(HttpOutcomeMapper.Status<GetTourDto>(kind, status));
        var model = new BookingFormModel { TourId = Guid.NewGuid() };

        // Act
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.Find("div.alert-danger[role='alert']"));

        // Assert
        cut.Find("div.alert-danger[role='alert']").TextContent.ShouldContain(expected, StringComparison.Ordinal);
        failures.Reports.ShouldBeEmpty();
    }

    [Fact]
    public async Task Clearing_the_tour_removes_its_details_without_another_read()
    {
        // Arrange
        var tour = BuildTourDto();
        toursApi.AddTour(tour);
        var reads = 0;
        toursApi.SetGetTourByIdHandler((_, _) =>
        {
            reads++;
            return Task.FromResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour));
        });
        var model = new BookingFormModel { TourId = tour.Id };
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(PriceBreakdown, StringComparison.Ordinal));

        // Act
        await cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = string.Empty });

        // Assert
        reads.ShouldBe(1);
        model.TourId.ShouldBeNull();
        cut.Markup.ShouldNotContain(PriceBreakdown, StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Loading tour details", StringComparison.Ordinal);
        cut.FindAll("div.alert-danger[role='alert']").ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_superseded_tour_read_that_ends_abnormally_is_ignored(bool failsAfterCancellation)
    {
        // Arrange
        var testCancellation = Xunit.TestContext.Current.CancellationToken;
        var older = BuildTourDto(name: "Older Tour");
        var newer = BuildTourDto(name: "Newer Tour", maxCustomers: 12, currentCustomerCount: 5);
        toursApi.AddTours([older, newer]);
        var olderStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var olderFailure = new TaskCompletionSource<HttpOutcome<GetTourDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        toursApi.SetGetTourByIdHandler(async (id, ct) =>
        {
            if (id != older.Id)
            {
                return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, newer);
            }

            olderStarted.SetResult();
            if (failsAfterCancellation)
            {
                return await olderFailure.Task;
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, older);
        });
        var model = new BookingFormModel();
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.FindAll("#tourId option").Count.ShouldBe(3));

        // Act
        var previous = cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = older.Id.ToString() });
        await olderStarted.Task.WaitAsync(testCancellation);
        await cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = newer.Id.ToString() });
        olderFailure.SetException(new InvalidOperationException("late failure"));
        await previous;

        // Assert
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("7 spots available", StringComparison.Ordinal));
        failures.Reports.ShouldBeEmpty();
        cut.FindAll("div.alert-danger[role='alert']").ShouldBeEmpty();
    }

    [Fact]
    public async Task Leaving_the_form_cancels_the_pending_tour_read()
    {
        // Arrange
        var testCancellation = Xunit.TestContext.Current.CancellationToken;
        var tour = BuildTourDto();
        toursApi.AddTour(tour);
        var started = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pendingRead = new TaskCompletionSource<HttpOutcome<GetTourDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        toursApi.SetGetTourByIdHandler((_, ct) =>
        {
            started.SetResult(ct);
            return pendingRead.Task;
        });
        var model = new BookingFormModel();
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, model));
        cut.WaitForAssertion(() => cut.FindAll("#tourId option").Count.ShouldBe(2));
        var selection = cut.Find("#tourId").ChangeAsync(new ChangeEventArgs { Value = tour.Id.ToString() });
        var readToken = await started.Task.WaitAsync(testCancellation);
        var cancelledBefore = readToken.IsCancellationRequested;

        // Act
        await DisposeComponentsAsync();
        pendingRead.SetResult(HttpOutcomeMapper.Succeeded(HttpStatusCode.OK, tour));
        await selection;

        // Assert
        cancelledBefore.ShouldBeFalse();
        readToken.IsCancellationRequested.ShouldBeTrue();
    }

    [Fact]
    public void A_replaced_booking_gets_its_own_validation_state()
    {
        // Arrange
        var first = new BookingFormModel();
        var second = new BookingFormModel { Notes = "Second booking" };
        var cut = Render<CustomerBookingCreateForm>(parameters => parameters.Add(form => form.Model, first));
        var firstContext = cut.Instance.EditContext;

        // Act
        cut.Render(parameters => parameters.Add(form => form.Model, second));

        // Assert
        var replaced = cut.Instance.EditContext.ShouldNotBeNull();
        replaced.ShouldNotBeSameAs(firstContext);
        replaced.Model.ShouldBeSameAs(second);
        cut.Find("#notes").GetAttribute("value").ShouldBe("Second booking");
    }
}
