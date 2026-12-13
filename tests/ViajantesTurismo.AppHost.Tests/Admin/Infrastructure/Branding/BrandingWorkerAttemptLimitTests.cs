using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Branding;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Branding;

[Trait(TestTraitNames.CategoryName, SharedKernel.IntegrationTesting.IntegrationTestTraitValues.DatabaseIntegrationCategory)]
[TestScope(TestScope.Integration)]
public sealed class BrandingWorkerAttemptLimitTests(PostgreSqlTestServerFixture fixture)
    : IClassFixture<PostgreSqlTestServerFixture>
{
    [Fact]
    public async Task A_fenced_delivery_on_its_last_attempt_is_deferred_without_using_it()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var expected = new BrandingWorkerDelivery(false, IntegrationEventConsumerLimits.MaxConsumeAttempts - 1,
            BrandingWorkerReproductionScenario.InitialTime.AddSeconds(1), null, false, false);

        // Act
        var delivery = await BrandingWorkerReproductionScenario.DeferFencedDeliveryAtLastAttempt(fixture, ct);

        // Assert
        delivery.ShouldBe(expected);
    }

    [Fact]
    public async Task An_unreadable_delivery_on_its_last_attempt_is_poisoned()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;

        // Act
        var delivery = await BrandingWorkerReproductionScenario.FailUnreadableDeliveryAtLastAttempt(fixture, ct);

        // Assert
        delivery.Poisoned.ShouldBeTrue();
        delivery.FailedAttempts.ShouldBe(IntegrationEventConsumerLimits.MaxConsumeAttempts);
        delivery.Processed.ShouldBeFalse();
        delivery.RetryAt.ShouldBeNull();
        delivery.ErrorType.ShouldNotBeNull().ShouldNotBe(typeof(BrandingProjectionRecoveringException).FullName);
    }
}
