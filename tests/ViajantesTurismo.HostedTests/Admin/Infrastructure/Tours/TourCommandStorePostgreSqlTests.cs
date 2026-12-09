using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.HostedTests.Admin.Infrastructure.Tours;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class TourCommandStorePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
{
    private TourStorePostgreSqlScenario? scenario;

    private TourStorePostgreSqlScenario Scenario =>
        scenario ?? throw new InvalidOperationException("Test scenario is not initialized.");

    public async ValueTask InitializeAsync()
    {
        scenario = await TourStorePostgreSqlScenario.Create(fixture, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (scenario is not null)
        {
            await scenario.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_payment_update_finds_the_tour_of_a_stored_booking_and_nothing_for_an_unknown_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await Scenario.Seed(tour, ct);

        // Act
        var found = await Scenario.GetByBookingIdForPaymentUpdate(booking.Id, ct);
        var missing = await Scenario.GetByBookingIdForPaymentUpdate(Guid.CreateVersion7(), ct);

        // Assert
        var loaded = found.ShouldNotBeNull();
        loaded.Id.ShouldBe(tour.Id);
        loaded.Bookings.ShouldHaveSingleItem().Id.ShouldBe(booking.Id);
        missing.ShouldBeNull();
    }

    [Fact]
    public async Task An_identifier_is_taken_only_when_a_tour_other_than_the_excluded_one_uses_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        await Scenario.Seed(tour, ct);

        // Act
        var whileEditingTheTour = await Scenario.IdentifierExistsExcluding(tour.Identifier, tour.Id, ct);
        var whileEditingAnotherTour = await Scenario.IdentifierExistsExcluding(tour.Identifier, Guid.CreateVersion7(), ct);
        var unusedIdentifier = await Scenario.IdentifierExistsExcluding(tour.Identifier + "-UNUSED", Guid.CreateVersion7(), ct);

        // Assert
        whileEditingTheTour.ShouldBeFalse();
        whileEditingAnotherTour.ShouldBeTrue();
        unusedIdentifier.ShouldBeFalse();
    }
}
