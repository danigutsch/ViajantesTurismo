using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure.Tours;
using ViajantesTurismo.Catalog.UnitTests.PublicContent;

namespace ViajantesTurismo.Catalog.UnitTests.InfrastructureRules;

/// <summary>Verifies Catalog gallery reads and placement rows that the in-memory provider can evaluate.</summary>
public sealed class CatalogGalleryInMemoryReadTests
{
    [Fact]
    public async Task Gallery_index_page_beyond_the_last_page_is_absent()
    {
        // Arrange
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var store = new EfCatalogGalleryReadStore(dbContext);

        // Act
        var index = await store.ListAlbums(PublicContentCultures.EnglishUnitedStates, "7", TestContext.Current.CancellationToken);

        // Assert
        index.ShouldBeNull();
    }

    [Fact]
    public async Task Placement_intent_row_keeps_its_tour_acceptance_time_and_bootstrap_wake_across_a_save()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await using var dbContext = EfPublicContentStoreTestDbContextFactory.Create();
        var intent = new CatalogGalleryPlacementIntentEntity
        {
            Id = Guid.CreateVersion7(),
            CatalogTourId = Guid.CreateVersion7(),
            Sequence = 3,
            AcceptedAtUtc = new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero),
            PhotoIds = [Guid.CreateVersion7()],
            BootstrapWakeId = Guid.CreateVersion7()
        };
        dbContext.Add(intent);
        await dbContext.SaveChangesAsync(ct);
        dbContext.ChangeTracker.Clear();

        // Act
        var stored = await dbContext.Set<CatalogGalleryPlacementIntentEntity>().SingleAsync(ct);

        // Assert
        stored.CatalogTourId.ShouldBe(intent.CatalogTourId);
        stored.AcceptedAtUtc.ShouldBe(intent.AcceptedAtUtc);
        stored.BootstrapWakeId.ShouldBe(intent.BootstrapWakeId);
        stored.PhotoIds.ShouldBe(intent.PhotoIds);
    }
}
