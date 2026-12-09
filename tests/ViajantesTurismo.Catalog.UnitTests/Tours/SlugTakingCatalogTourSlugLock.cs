using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;
using ViajantesTurismo.Catalog.Testing.Infrastructure;

namespace ViajantesTurismo.Catalog.UnitTests.Tours;

/// <summary>A slug lock under which every requested slug turns out to belong to another tour already.</summary>
internal sealed class SlugTakingCatalogTourSlugLock(TestEventStore eventStore) : ICatalogTourSlugLock
{
    private readonly TestCatalogTourSlugLock _inner = new();

    /// <summary>Gets the slugs requested so far, in order.</summary>
    public List<string> RequestedSlugs { get; } = [];

    /// <inheritdoc />
    public async ValueTask<IAsyncDisposable> Acquire(string slug, CancellationToken ct)
    {
        RequestedSlugs.Add(slug);
        var holderAdminTourId = Guid.CreateVersion7();
        var holder = CatalogTour.CreateDraft(Guid.CreateVersion7(), holderAdminTourId, "HOLDER", "Holder", Guid.CreateVersion7(), slug);
        await eventStore.Append(
            CatalogTourStreamIds.FromAdminTourId(holderAdminTourId), ExpectedStreamRevision.NoStream, holder.GetUncommittedEvents(), ct);
        return await _inner.Acquire(slug, ct);
    }
}
