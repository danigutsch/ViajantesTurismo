using SharedKernel.EventSourcing;
using ViajantesTurismo.Catalog.Application;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Names the Catalog projection runner and binds its telemetry to the Catalog activity source and meter.</summary>
internal static class CatalogProjectionRunnerOptions
{
    /// <summary>The stable name of the polling service that runs the Catalog projections.</summary>
    internal const string ServiceName = "catalog-projections";

    /// <summary>Gets the options of the Catalog projection runner, which share one set of instruments.</summary>
    internal static ProjectionRunnerOptions Instance
    {
        get;
    } = new(new ProjectionTelemetry(CatalogTelemetry.ActivitySource, CatalogTelemetry.Meter, "catalog"), ServiceName);
}
