using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ViajantesTurismo.Catalog.Application.Tests.Unit.PublicContent;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>
/// Loads one stored tour row into two contexts of the same in-memory database, so a test can save the newer
/// projection first and the older one second.
/// </summary>
internal sealed class EfTourReadModelRaceScenario : IAsyncDisposable
{
    private readonly string databaseName;
    private readonly InMemoryDatabaseRoot databaseRoot;
    private readonly CatalogDbContext newerContext;
    private readonly CatalogDbContext olderContext;

    private EfTourReadModelRaceScenario(
        string databaseName,
        InMemoryDatabaseRoot databaseRoot,
        CatalogTourReadModelEntity newer,
        CatalogTourReadModelEntity older,
        CatalogDbContext newerContext,
        CatalogDbContext olderContext)
    {
        this.databaseName = databaseName;
        this.databaseRoot = databaseRoot;
        Newer = newer;
        Older = older;
        this.newerContext = newerContext;
        this.olderContext = olderContext;
    }

    /// <summary>Gets the row as the newer projection loaded it.</summary>
    internal CatalogTourReadModelEntity Newer
    {
        get;
    }

    /// <summary>Gets the row as the older projection loaded it.</summary>
    internal CatalogTourReadModelEntity Older
    {
        get;
    }

    /// <summary>Stores a draft, lets the test set the watermarks of the stored row, and loads the row into both contexts.</summary>
    internal static async Task<EfTourReadModelRaceScenario> Seeded(Action<CatalogTourReadModelEntity> setWatermarks, CancellationToken ct)
    {
        var databaseName = Guid.NewGuid().ToString();
        var databaseRoot = new InMemoryDatabaseRoot();
        await using (var seedContext = EfPublicContentStoreTestDbContextFactory.Create(databaseName, databaseRoot))
        {
            var seedStore = new EfCatalogTourReadModelStore(seedContext);
            await seedStore.UpsertDraft(EfCatalogTourReadModelStoreTestsHelpers.CreateTour(Guid.CreateVersion7(), "Draft"), ct);
            var seedProjection = await seedContext.CatalogTourReadModels.SingleAsync(ct);
            setWatermarks(seedProjection);
            await seedContext.SaveChangesAsync(ct);
        }

        var newerContext = EfPublicContentStoreTestDbContextFactory.Create(databaseName, databaseRoot);
        var olderContext = EfPublicContentStoreTestDbContextFactory.Create(databaseName, databaseRoot);
        var newer = await newerContext.CatalogTourReadModels.SingleAsync(ct);
        var older = await olderContext.CatalogTourReadModels.SingleAsync(ct);
        return new EfTourReadModelRaceScenario(databaseName, databaseRoot, newer, older, newerContext, olderContext);
    }

    /// <summary>Saves the newer projection.</summary>
    internal async Task SaveNewer(CancellationToken ct) => await newerContext.SaveChangesAsync(ct);

    /// <summary>Saves the older projection.</summary>
    internal async Task SaveOlder(CancellationToken ct) => await olderContext.SaveChangesAsync(ct);

    /// <summary>Reads the stored row through a new context.</summary>
    internal async Task<CatalogTourReadModelEntity> ReadStored(CancellationToken ct)
    {
        await using var verificationContext = EfPublicContentStoreTestDbContextFactory.Create(databaseName, databaseRoot);
        return await verificationContext.CatalogTourReadModels.AsNoTracking().SingleAsync(ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await newerContext.DisposeAsync();
        await olderContext.DisposeAsync();
    }
}
