using ViajantesTurismo.Catalog.Application.Media;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Verifies who may change the gallery photos of a set of Catalog tours.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
[Trait(TestTraitNames.CapabilityName, TestTraits.MediaCapability)]
public sealed class CatalogGalleryMutationGuardTests
{
    [Fact]
    public async Task A_caller_with_publish_permission_is_permitted_without_any_tour_check()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var published = await scenario.SeedPublished("andes-2026", ct);
        var readsBefore = scenario.ReadModel.GetTourCallCount;

        // Act
        var result = await scenario.MutationGuard.Check([published.CatalogTourId, Guid.CreateVersion7()], canPublish: true, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.ShouldBe(GalleryEditPermit.Unrestricted);
        scenario.ReadModel.GetTourCallCount.ShouldBe(readsBefore);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_permitted_for_draft_tours_as_they_were_seen()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var first = await scenario.SeedDraft("andes-2026", ct);
        var second = await scenario.SeedDraft("patagonia-2026", ct);

        // Act
        var result = await scenario.MutationGuard.Check(
            [first.CatalogTourId, second.CatalogTourId, first.CatalogTourId], canPublish: false, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Ok);
        result.Value.CanPublish.ShouldBeFalse();
        result.Value.Tours.ShouldBe([new ObservedTourPublication(first.AdminTourId, 0), new ObservedTourPublication(second.AdminTourId, 0)]);
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_refused_for_an_unknown_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var unknown = Guid.CreateVersion7();

        // Act
        var refused = await scenario.MutationGuard.Check([unknown], canPublish: false, ct);

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Gallery changes require an existing draft tour or publication permission.");
    }

    [Fact]
    public async Task A_caller_without_publish_permission_is_refused_for_a_published_tour()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new CatalogTourAuthoringScenario();
        var draft = await scenario.SeedDraft("andes-2026", ct);
        var published = await scenario.SeedPublished("patagonia-2026", ct);
        Guid[] tours = [draft.CatalogTourId, published.CatalogTourId];

        // Act
        var refused = await scenario.MutationGuard.Check(tours, canPublish: false, ct);

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Published gallery changes require publication permission.");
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
        var refused = await scenario.MutationGuard.Check([mismatched.CatalogTourId], canPublish: false, ct);

        // Assert
        refused.Status.ShouldBe(ResultStatus.Forbidden);
        refused.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Gallery changes require publication permission while the tour projection does not match its history.");
    }
}
