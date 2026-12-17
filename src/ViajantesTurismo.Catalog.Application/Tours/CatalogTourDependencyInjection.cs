using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SharedKernel.Messaging.IntegrationEvents;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents;
using ViajantesTurismo.Admin.Contracts.IntegrationEvents.Tours;
using ViajantesTurismo.Catalog.Application.Gallery;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Catalog.Application.Tours;

/// <summary>Registers tour application operations and Admin tour event consumption.</summary>
internal static class CatalogTourDependencyInjection
{
    /// <summary>Registers the Catalog tour feature.</summary>
    internal static void AddCatalogToursApplication(this IServiceCollection services)
    {
        services.TryAddScoped<AdminTourCreatedIntegrationHandler>();
        JsonTypeInfo<AdminTourCreatedIntegrationEvent> adminTourCreatedJsonTypeInfo =
            AdminIntegrationEventJsonContext.Default.AdminTourCreatedIntegrationEvent;
        services.AddIntegrationEventConsumer(
            AdminTourCreatedIntegrationEvent.EventType,
            adminTourCreatedJsonTypeInfo);
        services.TryAddScoped<IIntegrationEventHandler<AdminTourRetiredIntegrationEvent>, AdminTourRetiredIntegrationHandler>();
        services.AddIntegrationEventConsumer(
            AdminTourRetiredIntegrationEvent.EventType,
            AdminIntegrationEventJsonContext.Default.AdminTourRetiredIntegrationEvent);
        services.TryAddScoped<CatalogTourPresentationService>();
        services.TryAddScoped<CatalogGalleryPlacementQueuedHandler>();
        services.AddIntegrationEventConsumer(CatalogGalleryPlacementQueuedIntegrationEvent.EventType,
            CatalogIntegrationEventJsonContext.Default.CatalogGalleryPlacementQueuedIntegrationEvent);
    }
}
