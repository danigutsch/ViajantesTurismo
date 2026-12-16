using SharedKernel.Mediator;
using SharedKernel.Npgsql.Testing;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Messaging;

/// <summary>Proves that of two concurrent requeues of one failed delivery only one commits with its audit.</summary>
[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class MessagingControlRacePostgreSqlTests(AppHostPostgreSqlFixture fixture) : IClassFixture<AppHostPostgreSqlFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Two_requeues_of_one_failed_delivery_release_it_once(bool sameRequest)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(eventId, """{"note":"requeue"}""", null, poisoned: true, processed: false, ct);
        var first = Guid.CreateVersion7();
        var second = sameRequest ? first : Guid.CreateVersion7();

        // Act
        Result<MessagingControlResult>[] raced;
        await using (var deliveries = await TableInsertLock.Take(database.DataSource, ["messaging.transport_messages"], ct))
        {
            var firstRun = scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, first, ct);
            await deliveries.WaitForWaiters(1, ct);
            var secondRun = scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, second, ct);
            await deliveries.WaitForWaiters(2, ct);
            await deliveries.Commit(ct);
            raced = await Task.WhenAll(firstRun, secondRun);
        }

        var winner = raced[0].IsSuccess ? first : second;
        var repeated = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, winner, ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        raced.Where(result => result.IsSuccess).ShouldHaveSingleItem();
        raced.Where(result => result.IsFailure).ShouldHaveSingleItem().ErrorDetails.ShouldBe(ConcurrencyConflictResults.Stale().ErrorDetails);
        repeated.IsSuccess.ShouldBeTrue();
        audits.ShouldHaveSingleItem().RequestId.ShouldBe(winner);
    }

    [Fact]
    public async Task A_delivery_that_fails_again_can_be_requeued_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var database = await fixture.CreateDatabase(ct);
        await using var scenario = await MessagingControlPostgreSqlScenario.Create(database.ConnectionString, ct);
        var eventId = Guid.CreateVersion7().ToString();
        await scenario.SeedCatalogDelivery(eventId, """{"note":"requeue"}""", null, poisoned: true, processed: false, ct);

        // Act
        var first = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, Guid.CreateVersion7(), ct);
        await scenario.PoisonCatalogDelivery(eventId, ct);
        var second = await scenario.Apply(MessagingControlAction.RequeueCatalogDelivery, eventId, Guid.CreateVersion7(), ct);
        var (poisonedAt, _, _) = await scenario.ReadDeliveryState(eventId, ct);
        var audits = await scenario.ReadAudits(eventId, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
        poisonedAt.ShouldBeNull();
        audits.Count.ShouldBe(2);
    }
}
