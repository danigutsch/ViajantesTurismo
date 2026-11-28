namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>The recorded credit of a photo with its review state and retained audit history.</summary>
/// <param name="ImageId">The credited image.</param>
/// <param name="Status">The review state.</param>
/// <param name="Credit">The recorded credit fields.</param>
/// <param name="Audit">The audit history, oldest first.</param>
public sealed record CatalogPhotoCreditReviewDto(
    Guid ImageId,
    CatalogPhotoCreditStatus Status,
    CatalogPhotoCreditDto Credit,
    IReadOnlyList<CatalogPhotoCreditAuditEntryDto> Audit);
