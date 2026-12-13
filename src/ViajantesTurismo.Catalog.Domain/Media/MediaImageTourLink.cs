namespace ViajantesTurismo.Catalog.Domain.Media;

/// <summary>
/// Says that a media image belongs to a Catalog tour. The gallery of the tour holds the order and the cover.
/// </summary>
/// <param name="CatalogTourId">The Catalog tour identifier.</param>
public sealed record MediaImageTourLink(Guid CatalogTourId);
