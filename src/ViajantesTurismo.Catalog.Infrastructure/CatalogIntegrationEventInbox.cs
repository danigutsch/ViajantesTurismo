using Microsoft.Extensions.DependencyInjection;
using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Infrastructure;

/// <summary>Binds the Catalog inbox to the Catalog consumer and runs each Catalog integration event handler once per event.</summary>
internal static class CatalogIntegrationEventInbox
{
    /// <summary>The prefix of Catalog integration event operations in the inbox.</summary>
    internal const string ScopePrefix = "catalog.integration-event.";

    /// <summary>Registers the Catalog inbox mapping and its duplicate recorder.</summary>
    internal static void Register(IServiceCollection services)
    {
        services.AddIntegrationEvents<CatalogDbContext>()
            .WithPostgreSqlInboxDuplicates(IntegrationEventConsumerNames.Catalog, ScopePrefix);
    }

    /// <summary>Registers the idempotent handler of every Catalog integration event that mutates Catalog state.</summary>
    internal static void AddIdempotentHandlers(IServiceCollection services)
    {
        var options = new IdempotentIntegrationEventOptions(
            ScopePrefix,
            new IntegrationEventHandlingTelemetry(CatalogTelemetry.ActivitySource, CatalogTelemetry.Meter, "catalog"));
        services.AddIdempotentIntegrationHandler<AdminTourCreatedIntegrationEvent, AdminTourCreatedIntegrationHandler>(options);
        services.AddIdempotentIntegrationHandler<CatalogGalleryPlacementQueuedIntegrationEvent, CatalogGalleryPlacementQueuedHandler>(options);
        services.AddIdempotentIntegrationHandler<MediaImageOriginalStoredIntegrationEvent, MediaImageOriginalStoredIntegrationHandler>(options);
    }
}
