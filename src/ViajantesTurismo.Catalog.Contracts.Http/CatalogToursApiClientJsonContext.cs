using System.Text.Json;
using System.Text.Json.Serialization;
using SharedKernel.HttpClients;
using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Contracts.Http;

/// <summary>Source-generated JSON serialization context for the Catalog tours API client.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ContractValidationProblemDto))]
[JsonSerializable(typeof(CatalogTourDto))]
[JsonSerializable(typeof(CatalogTourPageDto))]
[JsonSerializable(typeof(UpsertCatalogTourPresentationRequest))]
[JsonSerializable(typeof(CatalogTourPublicationRequest))]
[JsonSerializable(typeof(PublicMediaImageAccessibilityDraftRequest))]
[JsonSerializable(typeof(CatalogMediaImageDto))]
[JsonSerializable(typeof(CatalogMediaImageDto[]))]
[JsonSerializable(typeof(CatalogPendingImageReviewDto))]
[JsonSerializable(typeof(CatalogMediaImageVariantDto))]
[JsonSerializable(typeof(PublicMediaImageAccessibilityReviewRequest))]
[JsonSerializable(typeof(CatalogGalleryEditorStateDto))]
[JsonSerializable(typeof(GetCatalogGalleryPlacementStatusDto))]
[JsonSerializable(typeof(IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>))]
[JsonSerializable(typeof(GetCatalogGalleryRetryHealthDto))]
[JsonSerializable(typeof(GetCatalogInboxHealthDto))]
[JsonSerializable(typeof(GetCatalogInboxDuplicatePageDto))]
[JsonSerializable(typeof(CatalogGalleryPhotoOptionsRequest))]
[JsonSerializable(typeof(CatalogGalleryPhotoOptionsDto))]
[JsonSerializable(typeof(QueueCatalogGalleryPlacementRequest))]
[JsonSerializable(typeof(CatalogPhotoCreditDto))]
[JsonSerializable(typeof(CatalogPhotoCreditReviewDto))]
internal sealed partial class CatalogToursApiClientJsonContext : JsonSerializerContext;
