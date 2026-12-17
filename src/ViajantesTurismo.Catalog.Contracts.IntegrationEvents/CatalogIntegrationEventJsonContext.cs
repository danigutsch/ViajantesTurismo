using System.Text.Json.Serialization;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Media;
using ViajantesTurismo.Catalog.Contracts.IntegrationEvents.Tours;

namespace ViajantesTurismo.Catalog.Contracts.IntegrationEvents;

/// <summary>
/// Source-generated JSON metadata of the integration events the Catalog host produces. The Branding revision it serves belongs to
/// SharedKernel, which exposes its metadata as <c>BrandingEventJson.TypeInfo</c>.
/// </summary>
[JsonSerializable(typeof(MediaImageOriginalStoredIntegrationEvent))]
[JsonSerializable(typeof(CatalogTourRetirementAppliedIntegrationEvent))]
[JsonSerializable(typeof(CatalogGalleryPlacementQueuedIntegrationEvent))]
public sealed partial class CatalogIntegrationEventJsonContext : JsonSerializerContext;
