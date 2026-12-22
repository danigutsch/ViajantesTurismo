using ViajantesTurismo.Catalog.Application.Tours;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Named starting states for tours in the in-memory catalog read model.</summary>
internal static class CatalogTourSeeds
{
    /// <summary>Stores a tour that the public catalog shows.</summary>
    public static async ValueTask SeedPublished(
        this TestCatalogTourReadModelStore store,
        Guid tourId,
        string identifier,
        string title,
        string slug,
        long position = 1) => await store.Seed(tourId, identifier, title, slug, isPublished: true, position);

    /// <summary>Stores a tour that only management endpoints show.</summary>
    public static async ValueTask SeedUnpublished(
        this TestCatalogTourReadModelStore store,
        Guid tourId,
        string identifier,
        string title,
        string slug,
        long position = 1) => await store.Seed(tourId, identifier, title, slug, isPublished: false, position);

    private static async ValueTask Seed(
        this TestCatalogTourReadModelStore store,
        Guid tourId,
        string identifier,
        string title,
        string slug,
        bool isPublished,
        long position) => await store.UpsertDraft(
            new CatalogTourDraftReadModel(
                tourId,
                Guid.CreateVersion7(),
                identifier,
                title,
                slug,
                isPublished,
                position,
                TimeProvider.System.GetUtcNow()),
            TestContext.Current.CancellationToken);
}
