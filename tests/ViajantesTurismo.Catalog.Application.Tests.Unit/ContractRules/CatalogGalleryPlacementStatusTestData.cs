using ViajantesTurismo.Catalog.Contracts.Application;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.ContractRules;

/// <summary>Builds gallery placement statuses in a named starting state.</summary>
internal static class CatalogGalleryPlacementStatusTestData
{
    /// <summary>The time every status was accepted and is observed at.</summary>
    public static readonly DateTimeOffset ObservedAt = new(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Creates a pending placement that has no revision, no terminal time and no related wakes.</summary>
    public static GetCatalogGalleryPlacementStatusDto Pending() =>
        WithStatus(CatalogGalleryPlacementStatusDto.Pending);

    /// <summary>Creates a placement with the given status, no revision and no terminal time, optionally with related pending wakes.</summary>
    /// <param name="status">The placement status.</param>
    /// <param name="relatedPendingWakes">The related pending wakes, or <see langword="null"/> for none.</param>
    public static GetCatalogGalleryPlacementStatusDto WithStatus(
        CatalogGalleryPlacementStatusDto status,
        IReadOnlyList<CatalogGalleryPendingWakeDeliveryDto>? relatedPendingWakes = null) =>
        new(Guid.CreateVersion7(), 1, Guid.CreateVersion7(), status, null, ObservedAt, null)
        {
            RelatedPendingWakes = relatedPendingWakes
        };
}
