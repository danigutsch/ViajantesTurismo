using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Infrastructure;
using ViajantesTurismo.Catalog.Infrastructure.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Stages Gallery placements and their workflow wakes in one in-memory Catalog database.</summary>
internal sealed class CatalogGalleryWorkflowScenario : IAsyncDisposable
{
    private readonly ServiceProvider provider;

    private CatalogGalleryWorkflowScenario(ServiceProvider provider)
    {
        this.provider = provider;
    }

    /// <summary>Creates an empty scenario.</summary>
    internal static CatalogGalleryWorkflowScenario Create()
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddCatalogApplication();
        services.AddIntegrationEvents<CatalogDbContext>().WithOutbox();
        var name = Guid.CreateVersion7().ToString("N");
        var root = new InMemoryDatabaseRoot();
        services.AddDbContext<CatalogDbContext>(options =>
        {
            options.UseInMemoryDatabase(name, root).EnableServiceProviderCaching(false);
            services.ApplyDbContextOptionConfigurations<CatalogDbContext>(options, enableDevelopmentDiagnostics: false);
            options.UseRecordVersions();
        });
        services.AddSingleton(NpgsqlDataSource.Create("Host=localhost;Database=catalog-unit"));
        services.AddScoped<CatalogGalleryProcessStatusReader>();
        services.AddScoped<ICatalogGalleryPlacementIntentStore, EfCatalogGalleryPlacementIntentStore>();
        services.AddScoped<ICatalogGalleryOperationsQuery, CatalogGalleryOperationsQuery>();
        return new CatalogGalleryWorkflowScenario(services.BuildServiceProvider());
    }

    /// <summary>Accepts one placement for the tour and returns its intent, which is also its workflow ID.</summary>
    internal async Task<Guid> Accept(Guid catalogTourId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ICatalogGalleryPlacementIntentStore>();
        var sequence = await store.GetHighWatermark(catalogTourId, ct) + 1;
        (await store.TryEnqueue(catalogTourId, sequence, [Guid.CreateVersion7()], coverId: null, canPublish: true, ct)).ShouldBeTrue();
        return await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Set<CatalogGalleryPlacementIntentEntity>()
            .Where(intent => intent.CatalogTourId == catalogTourId && intent.Sequence == sequence)
            .Select(intent => intent.Id)
            .SingleAsync(ct);
    }

    /// <summary>Reads the pending wakes that carry the workflow ID.</summary>
    internal async Task<IReadOnlyList<Contracts.Application.CatalogGalleryPendingWakeDeliveryDto>> PendingWakes(Guid workflowId, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICatalogGalleryOperationsQuery>().ReadPendingWakesByWorkflow(workflowId, ct);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await provider.GetRequiredService<NpgsqlDataSource>().DisposeAsync();
        await provider.DisposeAsync();
    }
}
