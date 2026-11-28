namespace ViajantesTurismo.Catalog.Contracts.Application;

/// <summary>One audited change to a photo credit.</summary>
/// <param name="Operation">The completed operation.</param>
/// <param name="ActorId">The opaque identifier of the administrator who made the change.</param>
/// <param name="OccurredAt">When the change took place.</param>
public sealed record CatalogPhotoCreditAuditEntryDto(CatalogPhotoCreditOperation Operation, string ActorId, DateTimeOffset OccurredAt);
