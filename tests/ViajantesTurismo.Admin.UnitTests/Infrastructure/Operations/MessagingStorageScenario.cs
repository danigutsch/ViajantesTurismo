using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Operations;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

/// <summary>Shares one in-memory Admin database between the write outbox, the storage adapter and the read queries.</summary>
internal sealed class MessagingStorageScenario : IAsyncDisposable
{
    private readonly ServiceProvider provider;

    private MessagingStorageScenario(ServiceProvider provider)
    {
        this.provider = provider;
    }

    /// <summary>Creates an empty scenario.</summary>
    internal static MessagingStorageScenario Create()
    {
        var services = new ServiceCollection();
        services.AddSingleton(TimeProvider.System);
        services.AddAdminIntegrationEventContract();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddIntegrationEventTransportStorage<AdminWriteDbContext>();
        services.AddIntegrationEventOutboxStorage<AdminReadDbContext>();
        services.AddIntegrationEventTransportStorage<AdminReadDbContext>();
        var name = Guid.CreateVersion7().ToString("N");
        var root = new InMemoryDatabaseRoot();
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseInMemoryDatabase(name, root).EnableServiceProviderCaching(false);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
        });
        services.AddDbContext<AdminReadDbContext>(options =>
            options.UseInMemoryDatabase(name, root).EnableServiceProviderCaching(false));
        services.AddScoped<IMessagingStorage, SharedKernelMessagingStorage>();
        services.AddScoped<IOutboxDeliveryQuery, OutboxDeliveryQuery>();
        services.AddScoped<ICatalogDeliveryQuery, CatalogDeliveryQuery>();
        return new MessagingStorageScenario(services.BuildServiceProvider());
    }

    /// <summary>Enqueues one Admin tour event for the workflow and returns its stored event identifier.</summary>
    internal async Task<string> Enqueue(Guid workflow, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<IIntegrationEventOutbox>();
        var eventId = Guid.CreateVersion7();
        await outbox.Enqueue(
            new AdminTourCreatedIntegrationEvent(eventId, DateTimeOffset.UnixEpoch, Guid.CreateVersion7(), "TOUR-1", "Synthetic tour"), workflow, ct);
        await scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>().SaveChangesAsync(ct);
        return eventId.ToString();
    }

    /// <summary>Runs an action against the storage adapter in its own scope.</summary>
    internal async Task<T> WithStorage<T>(Func<IMessagingStorage, ValueTask<T>> action)
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IMessagingStorage>());
    }

    /// <summary>Runs an action against a delivery query in its own scope.</summary>
    internal async Task<T> WithQuery<TQuery, T>(Func<TQuery, Task<T>> action)
        where TQuery : notnull
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TQuery>());
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => provider.DisposeAsync();
}
