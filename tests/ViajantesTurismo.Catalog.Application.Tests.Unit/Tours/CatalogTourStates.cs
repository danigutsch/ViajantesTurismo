using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Creates Catalog tour aggregates in named starting states; the tour is <c>andes-2026</c> unless a test says otherwise.</summary>
internal static class CatalogTourStates
{
    /// <summary>Creates a draft that still holds its creation event.</summary>
    internal static CatalogTour NewDraft() =>
        CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());

    /// <summary>Creates a draft whose creation event was committed, so it holds no uncommitted event.</summary>
    internal static CatalogTour Draft()
    {
        var tour = NewDraft();
        tour.ClearUncommittedEvents();
        return tour;
    }

    /// <summary>Creates a published tour with a summary, whose events were committed.</summary>
    internal static CatalogTour Published()
    {
        var tour = NewDraft();
        if (tour.ChangePresentation(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "").IsFailure)
        {
            throw new InvalidOperationException("The draft tour rejected its presentation.");
        }

        if (tour.Publish().IsFailure)
        {
            throw new InvalidOperationException("The draft tour could not be published.");
        }

        tour.ClearUncommittedEvents();
        return tour;
    }

    /// <summary>Creates a retired draft whose events were committed.</summary>
    internal static CatalogTour Retired()
    {
        var tour = NewDraft();
        tour.Retire(tour.AdminTourId, Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        return tour;
    }

    /// <summary>Creates a draft whose gallery holds the photos with the cover, committed so that no event is uncommitted.</summary>
    internal static CatalogTour DraftWithGallery(IReadOnlyList<Guid> photoIds, Guid? coverId, TestGalleryPhotoInventory inventory)
    {
        var tour = NewDraft();
        if (tour.ChangeGallery(photoIds, coverId, inventory).IsFailure)
        {
            throw new InvalidOperationException("The draft tour rejected its gallery.");
        }

        tour.ClearUncommittedEvents();
        return tour;
    }
}
