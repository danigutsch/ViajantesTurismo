using SharedKernel.Messaging.IntegrationEvents.EntityFrameworkCore;
using ViajantesTurismo.Catalog.Application;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Provides the inbox options that the Catalog infrastructure gives its idempotent integration event handlers.</summary>
public static class CatalogIdempotencyOptions
{
    /// <summary>Gets the options with the Catalog inbox scope prefix and the Catalog telemetry.</summary>
    public static IdempotentIntegrationEventOptions Instance
    {
        get;
    } = new("catalog.integration-event.", new IntegrationEventHandlingTelemetry(CatalogTelemetry.ActivitySource, CatalogTelemetry.Meter, "catalog"));
}
