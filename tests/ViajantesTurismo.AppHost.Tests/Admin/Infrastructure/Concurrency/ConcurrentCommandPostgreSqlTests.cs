using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

/// <summary>Proves that of two commands that read the same version of a tour or a customer only one commits.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class ConcurrentCommandPostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    [Fact]
    public async Task Of_two_edits_of_one_tour_only_the_first_to_commit_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await ConcurrentCommandScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(scenario.RenameTour("First edit"), scenario.RenameTour("Second edit"), ct);
        var (tourName, _, _) = await scenario.Read(ct);

        // Assert
        raced.ShouldHaveOneWinnerAndOneStaleConflict();
        tourName.ShouldBe(raced[0] is null ? "First edit" : "Second edit");
    }

    [Fact]
    public async Task Of_two_edits_of_one_customer_only_the_first_to_commit_is_stored()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await ConcurrentCommandScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(scenario.RenameCustomer("First"), scenario.RenameCustomer("Second"), ct);
        var (_, firstName, _) = await scenario.Read(ct);

        // Assert
        raced.ShouldHaveOneWinnerAndOneStaleConflict();
        firstName.ShouldBe(raced[0] is null ? "First" : "Second");
    }

    [Fact]
    public async Task Notes_and_a_discount_for_one_booking_do_not_both_commit_on_the_same_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await ConcurrentCommandScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(
            scenario.ChangeNotes(scenario.FirstBookingId), scenario.ChangeDiscount(scenario.FirstBookingId), ct);

        // Assert
        raced.ShouldHaveOneWinnerAndOneStaleConflict();
    }

    [Fact]
    public async Task Two_bookings_do_not_both_take_the_last_place()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await ConcurrentCommandScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(
            scenario.ConfirmBooking(scenario.FirstBookingId), scenario.ConfirmBooking(scenario.SecondBookingId), ct);
        var (_, _, confirmed) = await scenario.Read(ct);

        // Assert
        raced.ShouldHaveOneWinnerAndOneStaleConflict();
        confirmed.ShouldBe(1);
    }

    [Fact]
    public async Task An_edit_of_a_tour_and_a_new_booking_on_it_do_not_both_commit_on_the_same_version()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await ConcurrentCommandScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(scenario.RenameTour("Edited"), scenario.AddBooking(Guid.CreateVersion7()), ct);

        // Assert
        raced.ShouldHaveOneWinnerAndOneStaleConflict();
    }
}
