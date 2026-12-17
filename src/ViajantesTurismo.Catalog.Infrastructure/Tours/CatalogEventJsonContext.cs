using System.Text.Json.Serialization;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Source-generated JSON metadata of the Catalog tour events that the event store persists.</summary>
[JsonSerializable(typeof(CatalogTourDraftCreated))]
[JsonSerializable(typeof(CatalogTourPresentationChanged))]
[JsonSerializable(typeof(CatalogTourGalleryChanged))]
[JsonSerializable(typeof(CatalogTourGalleryIntentRejected))]
[JsonSerializable(typeof(CatalogTourPublished))]
[JsonSerializable(typeof(CatalogTourUnpublished))]
[JsonSerializable(typeof(CatalogTourRetired))]
internal sealed partial class CatalogEventJsonContext : JsonSerializerContext;
