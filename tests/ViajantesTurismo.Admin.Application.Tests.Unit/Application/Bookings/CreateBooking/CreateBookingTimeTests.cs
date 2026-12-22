namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Bookings.CreateBooking;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, "Regression")]
public sealed class CreateBookingTimeTests
{
    [Fact]
    public async Task Captures_the_controlled_booking_creation_instant()
    {
        // Arrange
        var now = new DateTimeOffset(2030, 2, 3, 14, 0, 0, TimeSpan.Zero);
        var scenario = CreateBookingScenario.WithTourAt(now);
        var customer = scenario.AddCustomer();
        var command = scenario.CommandFor(customer.Id);
        // Act
        var result = await scenario.Handler.Handle(command, TestContext.Current.CancellationToken);
        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Tour.Bookings.ShouldHaveSingleItem().BookingDate.ShouldBe(now.UtcDateTime);
        scenario.Clock.ReadCount.ShouldBe(1);
    }
}
