using SharedKernel.EventSourcing;
using SharedKernel.Results;
using ViajantesTurismo.Catalog.Application.Tours;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Media;

/// <summary>Checks whether a caller may change the gallery photos of a tour.</summary>
public sealed class CatalogGalleryMutationGuard(
    ICatalogTourReadModelStore tourStore,
    IEventStore eventStore)
{
    /// <summary>Permits a gallery edit when every linked tour allows the caller's edit.</summary>
    /// <param name="catalogTourIds">All tours linked to the affected image.</param>
    /// <param name="canPublish">Whether the caller has the Catalog publication permission.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The permit that the image save must carry, or a forbidden result.</returns>
    /// <exception cref="ArgumentNullException">The tour identifiers are null.</exception>
    public async ValueTask<Result<GalleryEditPermit>> Check(IReadOnlyCollection<Guid> catalogTourIds, bool canPublish, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(catalogTourIds);

        if (canPublish)
        {
            return Result.Ok(GalleryEditPermit.Unrestricted);
        }

        var observed = new List<ObservedTourPublication>(catalogTourIds.Count);
        foreach (var id in catalogTourIds.Distinct())
        {
            var tour = await tourStore.GetTour(id, ct).ConfigureAwait(false);
            if (tour is null)
            {
                return Result.Forbidden<GalleryEditPermit>("Gallery changes require an existing draft tour or publication permission.");
            }

            var events = await eventStore.Load(CatalogTourStreamIds.FromAdminTourId(tour.AdminTourId), afterRevision: null, ct).ConfigureAwait(false);
            var history = events.OrderBy(envelope => envelope.Revision.Value).ToArray();
            var aggregate = CatalogTour.Rehydrate(history.Select(envelope => envelope.Data));
            if (aggregate.Id != id)
            {
                return Result.Forbidden<GalleryEditPermit>("Gallery changes require publication permission while the tour projection does not match its history.");
            }

            if (!aggregate.CanEditGallery(canPublish, tour.IsPubliclyVisible, tour.StreamVersion))
            {
                return Result.Forbidden<GalleryEditPermit>("Published gallery changes require publication permission.");
            }

            observed.Add(new ObservedTourPublication(tour.AdminTourId, GetPublicationRevision(history)));
        }

        return Result.Ok(new GalleryEditPermit(canPublish, observed));
    }

    private static long GetPublicationRevision(IReadOnlyList<EventEnvelope> history) =>
        history.LastOrDefault(static envelope => envelope.Data is CatalogTourPublished or CatalogTourUnpublished or CatalogTourRetired)
            ?.Revision.Value ?? 0;
}
