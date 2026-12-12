namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>The publication state of a tour at the time of a permission check.</summary>
/// <param name="AdminTourId">The Admin identifier that names the event stream of the tour.</param>
/// <param name="Revision">
/// The stream revision of the last event that published, unpublished or retired the tour, or zero when there is none.
/// </param>
public sealed record ObservedTourPublication(Guid AdminTourId, long Revision);
