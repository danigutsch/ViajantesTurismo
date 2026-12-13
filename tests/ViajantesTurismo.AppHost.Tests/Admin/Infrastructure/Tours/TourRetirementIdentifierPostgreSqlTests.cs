using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Tours.CreateTour;
using ViajantesTurismo.Admin.Application.Tours.DeleteTour;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Concurrency;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Tours;

/// <summary>Proves that one retirement identifier retires one tour and that a second use of it is refused.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class TourRetirementIdentifierPostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    private static readonly DateTimeOffset RequestedAt = new(2026, 12, 13, 10, 30, 0, TimeSpan.Zero);

    private static readonly CreateTourCommand Tour = new(
        Guid.CreateVersion7(), "RETIRE-ONE", "Retired once", new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 8), 1000m, 200m, 100m, 150m, "EUR", [], 1, 10);

    [Fact]
    public async Task An_identifier_that_already_retired_another_tour_is_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await CommandRaceScenario.Create(fixture, ct);
        var other = Tour with
        {
            TourId = Guid.CreateVersion7(),
            Identifier = "RETIRE-TWO"
        };
        await scenario.Prepare(Tour, ct);
        await scenario.Prepare(other, ct);
        var retirementId = Guid.CreateVersion7();

        // Act
        var first = await scenario.Send(new DeleteTourCommand(Tour.TourId, retirementId, "opaque-admin", RequestedAt), ct);
        var second = await scenario.Send(new DeleteTourCommand(other.TourId, retirementId, "opaque-admin", RequestedAt), ct);
        var retried = await scenario.Send(new DeleteTourCommand(other.TourId, Guid.CreateVersion7(), "opaque-admin", RequestedAt), ct);

        // Assert
        first.ShouldBeNull();
        second.ShouldBe(TourErrors.RetirementIdAlreadyUsed().ErrorDetails);
        retried.ShouldBeNull();
    }
}
