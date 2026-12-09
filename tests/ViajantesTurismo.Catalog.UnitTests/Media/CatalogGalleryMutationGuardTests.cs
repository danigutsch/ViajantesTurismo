using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.UnitTests.Tours;

namespace ViajantesTurismo.Catalog.UnitTests.Media;

/// <summary>Verifies who may take the gallery mutation lease of a set of Catalog tours.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogGalleryMutationGuardTests
{
    [Fact]
    public async Task A_caller_with_publish_permission_takes_the_lease_without_any_tour_check()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var published = await scenario.SeedPublished("andes-2026", ct);
        var readsBefore = scenario.ReadModel.GetTourCallCount;

        // Act
        var result = await scenario.MutationGuard.Acquire([published.CatalogTourId, Guid.CreateVersion7()], canPublish: true, ct);
        await using var lease = result.Value;

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        scenario.ReadModel.GetTourCallCount.ShouldBe(readsBefore);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_takes_the_lease_for_draft_tours()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var first = await scenario.SeedDraft("andes-2026", ct);
        var second = await scenario.SeedDraft("patagonia-2026", ct);

        // Act
        var result = await scenario.MutationGuard.Acquire(
            [first.CatalogTourId, second.CatalogTourId, first.CatalogTourId], canPublish: false, ct);
        await using var lease = result.Value;

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_refused_for_an_unknown_tour_and_the_lease_is_released()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var unknown = Guid.CreateVersion7();

        // Act
        var refused = await scenario.MutationGuard.Acquire([unknown], canPublish: false, ct);
        var retried = await scenario.MutationGuard.Acquire([unknown], canPublish: true, ct);
        await using var lease = retried.Value;

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Gallery changes require an existing draft tour or publication permission.");
        retried.Status.ShouldBe(ResultStatus.Ok);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_refused_for_a_published_tour_and_the_lease_is_released()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var draft = await scenario.SeedDraft("andes-2026", ct);
        var published = await scenario.SeedPublished("patagonia-2026", ct);
        Guid[] tours = [draft.CatalogTourId, published.CatalogTourId];

        // Act
        var refused = await scenario.MutationGuard.Acquire(tours, canPublish: false, ct);
        var retried = await scenario.MutationGuard.Acquire(tours, canPublish: true, ct);
        await using var lease = retried.Value;

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Published gallery changes require publication permission.");
        retried.Status.ShouldBe(ResultStatus.Ok);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_refused_when_the_projection_names_another_tour_than_its_stream()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var draft = await scenario.SeedDraft("andes-2026", ct);
        var mismatched = await scenario.SeedProjectionOfAnotherTour(draft, ct);

        // Act
        var refused = await scenario.MutationGuard.Acquire([mismatched.CatalogTourId], canPublish: false, ct);
        var retried = await scenario.MutationGuard.Acquire([mismatched.CatalogTourId], canPublish: true, ct);
        await using var lease = retried.Value;

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Gallery changes require publication permission while the tour projection does not match its history.");
        retried.Status.ShouldBe(ResultStatus.Ok);
    }
}
