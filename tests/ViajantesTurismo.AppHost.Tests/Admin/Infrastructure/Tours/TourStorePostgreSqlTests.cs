using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Testing.Behavior;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Tours;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class TourStorePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IAsyncLifetime, IClassFixture<PostgreSqlTestServerFixture>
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
    public async Task Finds_the_owning_tour_for_an_existing_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var bookingResult = BookingTestHelpers.AddSingleCustomerBooking(tour);
        bookingResult.IsSuccess.ShouldBeTrue();
        var booking = bookingResult.Value.ShouldNotBeNull();
        await Scenario.Seed(tour, ct);

        // Act
        var found = await Scenario.GetByBookingId(booking.Id, ct);
        var missing = await Scenario.GetByBookingId(Guid.CreateVersion7(), ct);

        // Assert
        found.ShouldNotBeNull().Id.ShouldBe(tour.Id);
        missing.ShouldBeNull();
    }

    [Fact]
    public async Task Finds_the_tour_and_its_bookings()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await Scenario.Seed(tour, ct);

        // Act
        var found = await Scenario.GetById(tour.Id, ct);
        var missing = await Scenario.GetById(Guid.CreateVersion7(), ct);

        // Assert
        var loadedTour = found.ShouldNotBeNull();
        loadedTour.Id.ShouldBe(tour.Id);
        loadedTour.Bookings.ShouldHaveSingleItem().Id.ShouldBe(booking.Id);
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

    [Fact]
    public async Task Failed_confirmation_result_rolls_the_confirmation_back()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await Scenario.Seed(tour, ct);
        var failure = Result.Conflict(detail: "Rejected after saving confirmation.");

        // Act
        var result = await Scenario.ConfirmWithOutcome(booking.Id, () => failure, ct);
        var reloaded = await Scenario.GetByBookingId(booking.Id, ct);

        // Assert
        result.ShouldBe(failure);
        reloaded.ShouldNotBeNull().Bookings.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }

    [Fact]
    public async Task Thrown_confirmation_failure_rolls_the_confirmation_back()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = EntityBuilders.BuildTour();
        var booking = BookingTestHelpers.AddSingleCustomerBooking(tour).Value;
        await Scenario.Seed(tour, ct);
        var failure = new InvalidOperationException("Confirmation failed after saving.");

        // Act
        Func<Task> confirm = () => Scenario.ConfirmWithOutcome(booking.Id, () => throw failure, ct);
        var exception = await confirm.ShouldThrow<InvalidOperationException>();
        var reloaded = await Scenario.GetByBookingId(booking.Id, ct);

        // Assert
        exception.ShouldBeSameAs(failure);
        reloaded.ShouldNotBeNull().Bookings.ShouldHaveSingleItem().IsPending.ShouldBeTrue();
    }
}
