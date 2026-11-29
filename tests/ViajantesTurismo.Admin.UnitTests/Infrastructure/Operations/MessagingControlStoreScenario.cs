using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using SharedKernel.EntityFrameworkCore;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Operations;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Infrastructure;
using ViajantesTurismo.Admin.Infrastructure.Operations;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Admin.UnitTests.Infrastructure.Operations;

/// <summary>Runs the messaging control store against an empty in-memory Admin write model.</summary>
internal sealed class MessagingControlStoreScenario : IAsyncDisposable
{
    /// <summary>The fixed clock time used for releases and audits.</summary>
    internal static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly ServiceProvider provider;

    private MessagingControlStoreScenario(ServiceProvider provider)
    {
        this.provider = provider;
    }

    /// <summary>Creates a scenario whose outbox and Catalog transport hold no messages.</summary>
    internal static MessagingControlStoreScenario Create(RecordingMessagingStorage? storage = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(Now));
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddIntegrationEventTransportStorage<AdminWriteDbContext>();
        var databaseName = Guid.CreateVersion7().ToString("N");
        var databaseRoot = new InMemoryDatabaseRoot();
        services.AddDbContext<AdminWriteDbContext>(options =>
        {
            options.UseInMemoryDatabase(databaseName, databaseRoot).EnableServiceProviderCaching(false);
            services.ApplyDbContextOptionConfigurations<AdminWriteDbContext>(options, enableDevelopmentDiagnostics: false);
        });
        services.AddSingleton<IMessagingStorage>(storage ?? new RecordingMessagingStorage());
        services.AddScoped<IMessagingControlStore, MessagingControlStore>();
        return new MessagingControlStoreScenario(services.BuildServiceProvider());
    }

    /// <summary>Creates a confirmed command for the given action and request.</summary>
    internal static ApplyMessagingControlCommand Command(MessagingControlAction action, Guid requestId, string eventId = "event-1") =>
        new(action, eventId, new CreateMessagingControlDto { RequestId = requestId, Confirmed = true, Reason = "reason" }, "operator-1");

    /// <summary>Stores an accepted audit as if an earlier request had succeeded.</summary>
    internal async Task SeedAudit(ApplyMessagingControlCommand command, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        database.Set<MessagingControlAudit>().Add(new MessagingControlAudit(
            command.Input.RequestId, command.Action, command.EventId, command.ActorId, "reason", Now.AddMinutes(-5)));
        await database.SaveChangesAsync(ct);
    }

    /// <summary>Applies one control in its own scope, as the command pipeline does.</summary>
    internal async Task<Result<MessagingControlResult>> Apply(ApplyMessagingControlCommand command, CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IMessagingControlStore>();
        return await store.Apply(command, "reason", ct);
    }

    /// <summary>Counts the retained audit records.</summary>
    internal async Task<int> CountAudits(CancellationToken ct)
    {
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AdminWriteDbContext>();
        return await database.Set<MessagingControlAudit>().CountAsync(ct);
    }

    /// <summary>Creates a write context over the production SharedKernel mappings without sharing a cached model.</summary>
    internal static AdminWriteDbContext CreateMappedModelContext()
    {
        var services = new ServiceCollection();
        services.AddIntegrationEventOutbox<AdminWriteDbContext>();
        services.AddPostgreSqlIntegrationEventTransportProducer<AdminWriteDbContext>(IntegrationEventConsumerNames.Catalog);
        using var provider = services.BuildServiceProvider();
        var options = new DbContextOptionsBuilder<AdminWriteDbContext>()
            .UseNpgsql("Host=localhost;Database=admin-model")
            .EnableServiceProviderCaching(false)
            .Options;
        return new AdminWriteDbContext(options, provider.GetServices<IDbContextConfiguration<AdminWriteDbContext>>());
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => provider.DisposeAsync();

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
