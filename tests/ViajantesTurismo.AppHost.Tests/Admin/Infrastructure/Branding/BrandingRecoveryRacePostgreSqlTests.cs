using SharedKernel.Mediator;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

/// <summary>Proves that of two concurrent changes of the Branding recovery only one commits with its audit.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class BrandingRecoveryRacePostgreSqlTests(PostgreSqlTestServerFixture fixture) : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task Two_first_starts_begin_one_recovery()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await BrandingRecoveryRaceScenario.Create(fixture, ct);

        // Act
        var raced = await scenario.Race(
            BrandingRecoveryRaceScenario.Recovery,
            BrandingRecoveryRaceScenario.Begin(Guid.CreateVersion7(), "First reason"),
            BrandingRecoveryRaceScenario.Begin(Guid.CreateVersion7(), "Second reason"),
            ct);
        var (reason, _, actions) = await BrandingRecoveryRaceScenario.Read(scenario, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        reason.ShouldBe(raced[0] is null ? "First reason" : "Second reason");
        actions.ShouldBe(1);
    }

    [Fact]
    public async Task The_same_start_sent_twice_at_once_is_recorded_once_and_a_repeat_succeeds()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await BrandingRecoveryRaceScenario.Create(fixture, ct);
        var requestId = Guid.CreateVersion7();

        // Act
        var raced = await scenario.Race(
            BrandingRecoveryRaceScenario.Recovery,
            BrandingRecoveryRaceScenario.Begin(requestId, "One reason"),
            BrandingRecoveryRaceScenario.Begin(requestId, "One reason"),
            ct);
        var repeated = await scenario.Send(BrandingRecoveryRaceScenario.Begin(requestId, "One reason"), ct);
        var (_, _, actions) = await BrandingRecoveryRaceScenario.Read(scenario, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        repeated.ShouldBeNull();
        actions.ShouldBe(1);
    }

    [Fact]
    public async Task Two_reseed_authorizations_store_one()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = await BrandingRecoveryRaceScenario.Create(fixture, ct);
        await scenario.Prepare(BrandingRecoveryRaceScenario.Begin(Guid.CreateVersion7(), "Projection lost"), ct);
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        // Act
        var raced = await scenario.Race(
            BrandingRecoveryRaceScenario.Recovery, BrandingRecoveryRaceScenario.Authorize(first), BrandingRecoveryRaceScenario.Authorize(second), ct);
        var (_, eventId, actions) = await BrandingRecoveryRaceScenario.Read(scenario, ct);

        // Assert
        raced.Where(error => error is null).ShouldHaveSingleItem();
        raced.Where(error => error is not null).ShouldHaveSingleItem().ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        eventId.ShouldBe(raced[0] is null ? first : second);
        actions.ShouldBe(2);
    }
}
