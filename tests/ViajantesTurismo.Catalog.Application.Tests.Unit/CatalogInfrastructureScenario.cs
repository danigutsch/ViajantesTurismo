using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SharedKernel.Messaging;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Catalog.Infrastructure;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Built Catalog infrastructure service provider with helpers to resolve registrations and read their state.</summary>
/// <param name="provider">Service provider under test, disposed with the scenario.</param>
internal sealed class CatalogInfrastructureScenario(ServiceProvider provider) : IDisposable
{
    private readonly IHostedService[] hostedServices = [.. provider.GetServices<IHostedService>()];

    /// <summary>Returns whether a hosted service of exactly the given type is registered.</summary>
    public bool ContainsHostedService<TService>()
    {
        return hostedServices.Any(service => service.GetType() == typeof(TService));
    }

    /// <summary>Returns whether a hosted service is the named outbox relay generic type over the given context.</summary>
    public bool ContainsHostedService<TContext>(string genericTypeName)
    {
        return hostedServices.Any(service =>
        {
            var type = service.GetType();
            return type.Assembly == typeof(SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore.IntegrationEventOutboxRelayOptions).Assembly
                && type.IsGenericType
                && type.GetGenericTypeDefinition().Name == genericTypeName
                && type.GenericTypeArguments.Single() == typeof(TContext);
        });
    }

    /// <summary>Resolves the service, or returns null when it is not registered.</summary>
    public TService? Resolve<TService>()
        where TService : class
    {
        return provider.GetService<TService>();
    }

    /// <summary>Resolves a service the test needs as input, and throws when it is not registered.</summary>
    public TService Require<TService>()
        where TService : class
    {
        return provider.GetRequiredService<TService>();
    }

    /// <summary>Resolves every registration of the service.</summary>
    public IReadOnlyList<TService> ResolveAll<TService>()
        where TService : notnull
    {
        return [.. provider.GetServices<TService>()];
    }

    /// <summary>Resolves the service once in each of two separate scopes.</summary>
    public ScopedResolutions<TService> ResolveInTwoScopes<TService>()
        where TService : class
    {
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();

        var first = firstScope.ServiceProvider.GetRequiredService<TService>();
        var second = secondScope.ServiceProvider.GetRequiredService<TService>();

        return new ScopedResolutions<TService>(first, second);
    }

    /// <summary>Returns whether sensitive data logging is enabled on the context options.</summary>
    public bool IsSensitiveDataLoggingEnabled<TContext>()
        where TContext : DbContext
    {
        var options = provider.GetRequiredService<DbContextOptions<TContext>>();
        return options.FindExtension<Microsoft.EntityFrameworkCore.Infrastructure.CoreOptionsExtension>()?.IsSensitiveDataLoggingEnabled ?? false;
    }

    /// <summary>Returns whether the default outbox is the one keyed to the context.</summary>
    public bool DefaultOutboxBelongsTo<TContext>()
        where TContext : DbContext
    {
        using var scope = provider.CreateScope();
        var defaultOutbox = scope.ServiceProvider.GetRequiredService<IIntegrationEventOutbox>();
        var contextOutbox = scope.ServiceProvider.GetRequiredKeyedService<IIntegrationEventOutbox>(typeof(TContext));
        return ReferenceEquals(defaultOutbox, contextOutbox);
    }

    /// <summary>Returns the schema and table name of the context outbox message entity.</summary>
    public (string? Schema, string? Table) OutboxTable<TContext>()
        where TContext : DbContext
    {
        using var scope = provider.CreateScope();
        var entityType = scope.ServiceProvider.GetRequiredService<TContext>().Model.GetEntityTypes()
            .ShouldHaveSingleItem(entity => entity.ClrType.Name == "IntegrationEventOutboxMessage");
        return (entityType.GetSchema(), entityType.GetTableName());
    }

    /// <summary>Publishes through the Catalog relay route and returns any durable transport targets.</summary>
    public async Task<string[]> RouteOutboxEvent<TEvent>(TEvent integrationEvent, CancellationToken ct)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var serializer = services.GetRequiredService<IIntegrationEventSerializer>();
        var payload = serializer.SerializePayload(integrationEvent);
        var envelope = new EventEnvelope(
            "cloudevents", "1.0", integrationEvent.EventId.ToString(), new Uri("urn:viajantes:catalog"),
            TEvent.EventType, TEvent.EventVersion, integrationEvent.OccurredAt, null, payload.DataContentType, null,
            payload.Payload, payload.Encoding, null);
        var relayPublisher = services.GetKeyedService<IEventEnvelopePublisher>(typeof(CatalogDbContext))
            ?? services.GetRequiredService<IEventEnvelopePublisher>();
        await relayPublisher.Publish(envelope, ct);

        var context = services.GetRequiredService<CatalogDbContext>();
        return
        [
            .. context.ChangeTracker.Entries()
                .Where(entry => entry.Metadata.GetTableName() == "transport_messages")
                .Select(entry => entry.Property("ConsumerName").CurrentValue)
                .OfType<string>()
        ];
    }

    /// <summary>Disposes the underlying service provider.</summary>
    public void Dispose()
    {
        provider.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
