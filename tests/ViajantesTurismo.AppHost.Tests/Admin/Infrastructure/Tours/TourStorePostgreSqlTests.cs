using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Infrastructure;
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
    public async Task Yearly_editions_share_a_name_under_their_own_identifiers()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var firstEdition = EntityBuilders.BuildTour(new TourOptions(Identifier: "ANDES-2030", Name: "Andes Crossing"));
        var nextEdition = EntityBuilders.BuildTour(new TourOptions(Identifier: "ANDES-2031", Name: "Andes Crossing"));
        await Scenario.Seed(firstEdition, ct);

        // Act
        await Scenario.Seed(nextEdition, ct);
        var first = await Scenario.GetById(firstEdition.Id, ct);
        var next = await Scenario.GetById(nextEdition.Id, ct);

        // Assert
        first.ShouldNotBeNull().Name.ShouldBe("Andes Crossing");
        next.ShouldNotBeNull().Name.ShouldBe("Andes Crossing");
    }

    [Fact]
    public async Task Losing_a_race_for_an_identifier_reports_the_lost_race()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await Scenario.Seed(EntityBuilders.BuildTour(new TourOptions(Identifier: "ANDES-2030")), ct);
        var late = EntityBuilders.BuildTour(new TourOptions(Identifier: "ANDES-2030"));

        // Act
        Func<Task> save = () => Scenario.Seed(late, ct);
        var violation = await save.ShouldThrow<UniqueConstraintViolationException>();

        // Assert
        violation.Rule.ShouldBe(AdminUniqueRules.LostRace);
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
