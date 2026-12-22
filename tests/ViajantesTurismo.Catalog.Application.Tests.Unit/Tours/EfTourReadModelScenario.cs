using ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>
/// Wires the EF tour read model store over a new in-memory database. Edits and publications are projected at a
/// stream version that is also their position.
/// </summary>
internal sealed class EfTourReadModelScenario : IAsyncDisposable
{
    private readonly CatalogDbContext dbContext = EfPublicContentStoreTestDbContextFactory.Create();

    private EfTourReadModelScenario()
    {
        Store = new EfCatalogTourReadModelStore(dbContext);
    }

    /// <summary>Gets the store under test.</summary>
    internal EfCatalogTourReadModelStore Store
    {
        get;
    }

    /// <summary>Creates a scenario whose database holds no tour.</summary>
    internal static EfTourReadModelScenario Empty() => new();

    /// <summary>Stores an unpublished draft whose title is also its slug.</summary>
    internal async Task HasDraft(Guid id, string title, CancellationToken ct) =>
        await Store.UpsertDraft(EfCatalogTourReadModelStoreTestsHelpers.CreateTour(id, title), ct);

    /// <summary>Stores a draft with the slug and published state.</summary>
    internal async Task HasDraft(Guid id, string title, string slug, bool isPublished, CancellationToken ct) =>
        await Store.UpsertDraft(EfCatalogTourReadModelStoreTestsHelpers.CreateTour(id, title, slug, isPublished), ct);

    /// <summary>Stores the draft as given.</summary>
    internal async Task HasDraft(CatalogTourDraftReadModel tour, CancellationToken ct) => await Store.UpsertDraft(tour, ct);

    /// <summary>Projects a presentation edit at the stream version and returns the projected tour, or null when it is unknown.</summary>
    internal async Task<CatalogTourDraftReadModel?> Edit(Guid id, CatalogTourPresentationUpdate update, long streamVersion, CancellationToken ct) =>
        await Store.UpdatePresentation(id, update, streamVersion, streamVersion, TimeProvider.System.GetUtcNow(), ct);

    /// <summary>Projects a publication change at the stream version and returns the projected tour, or null when it is unknown.</summary>
    internal async Task<CatalogTourDraftReadModel?> SetPublished(Guid id, bool isPublished, long streamVersion, CancellationToken ct) =>
        await Store.SetPublicationStatus(id, isPublished, streamVersion, streamVersion, TimeProvider.System.GetUtcNow(), ct);

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await dbContext.DisposeAsync();
}
