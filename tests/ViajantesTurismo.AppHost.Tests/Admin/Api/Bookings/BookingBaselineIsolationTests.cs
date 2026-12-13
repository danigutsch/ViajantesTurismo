using SharedKernel.Testing;
using ViajantesTurismo.AppHost.Tests.Admin.Api.Infrastructure;
using ViajantesTurismo.Admin.Testing.Integration.Helpers;
namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Bookings;

[Trait(TestTraitNames.CategoryName, TestTraits.SmokeCategory)]
[Trait(TestTraitNames.AreaName, TestTraits.BookingsArea)]
[TestScope(TestScope.Integration)]
public sealed class BookingBaselineIsolationTests(ApiFixture fixture) : IClassFixture<ApiFixture>
{
    [Fact]
    public async Task New_tour_has_no_bookings()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var tour = await fixture.Client.CreateTestTour(
            "empty-bookings",
            "Empty bookings",
            cancellationToken);

        // Act
        var bookings = await fixture.Client.ReadTourBookingPage(tour.Id, cancellationToken);

        // Assert
        bookings.ShouldBeEmpty();
    }
}
