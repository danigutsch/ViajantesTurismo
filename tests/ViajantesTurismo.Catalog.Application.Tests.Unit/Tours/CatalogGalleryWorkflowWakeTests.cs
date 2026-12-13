using SharedKernel.Testing;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

[TestScope(TestScope.Component)]
public sealed class CatalogGalleryWorkflowWakeTests
{
    [Fact]
    public async Task An_accepted_placement_queues_its_wake_under_its_own_workflow_ID()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var scenario = CatalogGalleryWorkflowScenario.Create();
        var workflow = await scenario.Accept(Guid.CreateVersion7(), ct);
        await scenario.Accept(Guid.CreateVersion7(), ct);

        // Act
        var wakes = await scenario.PendingWakes(workflow, ct);
        var unknown = await scenario.PendingWakes(Guid.CreateVersion7(), ct);

        // Assert
        var wake = wakes.ShouldHaveSingleItem();
        wake.EventId.ShouldBe(workflow);
        wake.FailedAttempts.ShouldBe(0);
        wake.NextAttemptAt.ShouldBeNull();
        unknown.ShouldBeEmpty();
    }
}
