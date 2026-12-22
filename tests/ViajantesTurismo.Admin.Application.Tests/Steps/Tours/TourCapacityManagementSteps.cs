
namespace ViajantesTurismo.Admin.Application.Tests.Steps.Tours;

[Binding]
public sealed class TourCapacityManagementSteps(
    TourContext tourContext,
    CustomerContext customerContext,
    BookingContext bookingContext)
{
    [Given("I have valid tour details")]
    public void GivenIHaveValidTourDetails() => tourContext.HaveValidDetails();

    [Given("a tour exists with minimum (.*) and maximum (.*) customers")]
    public void GivenATourExistsWithMinimumAndMaximumCustomers(int minCustomers, int maxCustomers) => tourContext.Tour = EntityBuilders.BuildTour(new TourOptions(
        Capacity: new TourCapacityOptions(MinCustomers: minCustomers, MaxCustomers: maxCustomers)));

    [Given("the tour has (.*) confirmed bookings? with (.*) customers? each")]
    [Given("the tour has (.*) confirmed booking with (.*) customers?")]
    public void GivenTheTourHasConfirmedBookingsWithCustomersEach(int bookingCount, int customersPerBooking)
    {
        var customers = customersPerBooking switch
        {
            1 => BookingTestHelpers.CreateConfirmedSingleBookings(tourContext.Tour, bookingCount),
            2 => BookingTestHelpers.CreateConfirmedDoubleBookings(tourContext.Tour, bookingCount),
            _ => throw new ArgumentException($"Unsupported customer count: {customersPerBooking}")
        };

        customerContext.Remember(customers);
    }

    [Given("the tour has (.*) pending bookings? with (.*) customers? each")]
    [Given("the tour has (.*) pending booking with (.*) customer")]
    public void GivenTheTourHasPendingBookingsWithCustomersEach(int bookingCount, int customersPerBooking)
    {
        var customers = BookingTestHelpers.CreatePendingSingleBookings(tourContext.Tour, bookingCount);
        customers.Count.ShouldBe(bookingCount * customersPerBooking);
        customerContext.Remember(customers);
    }

    [Given("the tour has (.*) cancelled bookings? with (.*) customers? each")]
    [Given("the tour has (.*) cancelled booking with (.*) customer")]
    public void GivenTheTourHasCancelledBookingsWithCustomersEach(int bookingCount, int customersPerBooking)
    {
        var customers = BookingTestHelpers.CreateCancelledSingleBookings(tourContext.Tour, bookingCount);
        customers.Count.ShouldBe(bookingCount * customersPerBooking);
        customerContext.Remember(customers);
    }

    [Given("a third customer exists")]
    [Given("a fourth customer exists")]
    public void GivenAFourthCustomerExists() => customerContext.AddAnotherCustomer();

    [When("I create a tour with minimum (.*) and maximum (.*) customers")]
    [When("I try to create a tour with minimum (.*) and maximum (.*) customers")]
    public void WhenICreateATourWithMinimumAndMaximumCustomers(int minCustomers, int maxCustomers) => tourContext.RecordCreation(tourContext.CreateFromDetails(minCustomers, maxCustomers));

    [When("I update the capacity to minimum (.*) and maximum (.*)")]
    [When("I try to update the capacity to minimum (.*) and maximum (.*)")]
    public void WhenIUpdateTheCapacityToMinimumAndMaximum(int minCustomers, int maxCustomers) => tourContext.CapacityUpdateResult = tourContext.Tour.UpdateCapacity(minCustomers, maxCustomers);

    [When("I try to add a booking for the third customer")]
    public void WhenITryToAddABookingForTheThirdCustomer()
    {
        var result = tourContext.AddBooking(BookingRequests.For(customerContext.Customers.ElementAt(2).Id));

        result.ShouldBeSuccess().Confirm();

        bookingContext.BookingCreationResult = result;
    }

    [When("I try to add a booking for a fourth customer")]
    public void WhenITryToAddABookingForAFourthCustomer()
    {
        if (customerContext.Customers.Count < 4)
        {
            customerContext.AddAnotherCustomer();
        }

        bookingContext.BookingCreationResult = tourContext.AddBooking(BookingRequests.For(customerContext.Customers.ElementAt(3).Id));
    }

    [Then("the minimum capacity should be (.*)")]
    public void ThenTheMinimumCapacityShouldBe(int expected)
    {
        tourContext.Tour.Capacity.MinCustomers.ShouldBe(expected);
    }

    [Then("the maximum capacity should be (.*)")]
    public void ThenTheMaximumCapacityShouldBe(int expected)
    {
        tourContext.Tour.Capacity.MaxCustomers.ShouldBe(expected);
    }

    [Then("the capacity update should succeed")]
    public void ThenTheCapacityUpdateShouldSucceed() => tourContext.CapacityUpdateResult.ShouldNotBeNull().ShouldBeSuccess();

    [Then("the capacity update should fail")]
    public void ThenTheCapacityUpdateShouldFail() => tourContext.CapacityUpdateResult.ShouldHaveFailed();

    [Then("the error should indicate cannot reduce capacity below current bookings")]
    public void ThenTheErrorShouldIndicateCannotReduceCapacityBelowCurrentBookings()
    {
        var error = tourContext.CapacityUpdateResult.ShouldHaveFailed();
        error.Detail.ShouldContain("capacity", StringComparison.OrdinalIgnoreCase);
        error.Detail.ShouldContain("current", StringComparison.OrdinalIgnoreCase);
        error.Detail.ShouldContain("booking", StringComparison.OrdinalIgnoreCase);
    }

    [Then("the tour creation should fail")]
    public void ThenTheTourCreationShouldFail() => tourContext.CreationResult.ShouldHaveFailed();

    [Then("the error should indicate max must be at least min")]
    public void ThenTheErrorShouldIndicateMaxMustBeAtLeastMin() => tourContext.CreationResult.ShouldHaveFailed().ShouldMentionInValidation("maximum", "minimum");

    [Then("the error should indicate minimum must be at least 1")]
    public void ThenTheErrorShouldIndicateMinimumMustBeAtLeast() => tourContext.CreationResult.ShouldHaveFailed().ShouldMentionInValidation("Minimum", "1");

    [Then("the error should indicate maximum cannot exceed 20")]
    public void ThenTheErrorShouldIndicateMaximumCannotExceed() => tourContext.CreationResult.ShouldHaveFailed().ShouldMentionInValidation("Maximum", "20");

    [Then("the error should indicate the tour is fully booked")]
    public void ThenTheErrorShouldIndicateTheTourIsFullyBooked() => bookingContext.BookingCreationResult.ShouldHaveFailed().Detail.ShouldContain("fully booked", StringComparison.OrdinalIgnoreCase);

    [Then("the current customer count should be (.*)")]
    public void ThenTheCurrentCustomerCountShouldBe(int expected)
    {
        tourContext.Tour.CurrentCustomerCount.ShouldBe(expected);
    }

    [Then("the available spots should be (.*)")]
    public void ThenTheAvailableSpotsShouldBe(int expected)
    {
        tourContext.Tour.AvailableSpots.ShouldBe(expected);
    }

    [Then("the tour should not be at minimum capacity")]
    public void ThenTheTourShouldNotBeAtMinimumCapacity()
    {
        tourContext.Tour.IsAtMinimumCapacity.ShouldBeFalse();
    }

    [Then("the tour should not be fully booked")]
    public void ThenTheTourShouldNotBeFullyBooked()
    {
        tourContext.Tour.IsFullyBooked.ShouldBeFalse();
    }

    [When("every confirmed booking is completed")]
    public void WhenEveryConfirmedBookingIsCompleted()
    {
        foreach (var booking in tourContext.Tour.Bookings.Where(booking => booking.IsConfirmed).ToArray())
        {
            tourContext.Tour.CompleteBooking(booking.Id).IsSuccess.ShouldBeTrue();
        }
    }

    [Then("the tour should be fully booked")]
    public void ThenTheTourShouldBeFullyBooked()
    {
        tourContext.Tour.IsFullyBooked.ShouldBeTrue();
    }

    [Then("the tour should be at minimum capacity")]
    public void ThenTheTourShouldBeAtMinimumCapacity()
    {
        tourContext.Tour.IsAtMinimumCapacity.ShouldBeTrue();
    }
}
