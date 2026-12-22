namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CreateBooking;

/// <summary>Named expectations about what a create booking scenario ended up storing.</summary>
internal static class CreateBookingScenarioAssertions
{
    /// <summary>Asserts that the handler added no booking to the tour and saved nothing.</summary>
    public static void ShouldHaveBookedNothing(this CreateBookingScenario scenario)
    {
        scenario.Tour.Bookings.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
