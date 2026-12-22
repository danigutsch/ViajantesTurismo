using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Named starting states of the Catalog tour aggregate.</summary>
internal static class CatalogTourStartingStates
{
    /// <summary>Gets the seven presentation values of the Camino Norte sample, in the order that <c>ChangePresentation</c> takes them.</summary>
    public static string[] CaminoNortePresentationValues() =>
    [
        "Camino Norte",
        "camino-norte",
        "Ride the Camino Norte.",
        "A detailed customer-facing description.",
        "Day one: depart by bicycle.",
        "Camino Norte cycling tour",
        "Cycle the Camino Norte with Viajantes Turismo.",
    ];

    /// <summary>Creates an unpublished draft named <c>Draft Tour</c> whose creation event is still uncommitted.</summary>
    public static CatalogTour Draft() =>
        CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "TOUR-2026", "Draft Tour", Guid.CreateVersion7());

    /// <summary>Creates an unpublished draft that has no uncommitted events.</summary>
    public static CatalogTour DraftWithoutUncommittedEvents()
    {
        var tour = Draft();
        tour.ClearUncommittedEvents();

        return tour;
    }

    /// <summary>Creates an unpublished draft that carries the Camino Norte presentation; its events are still uncommitted.</summary>
    public static CatalogTour DraftPresentedAsCaminoNorte()
    {
        var tour = Draft();
        var values = CaminoNortePresentationValues();
        tour.ChangePresentation(values[0], values[1], values[2], values[3], values[4], values[5], values[6]).IsSuccess.ShouldBeTrue();

        return tour;
    }

    /// <summary>Creates a published tour that carries the Camino Norte presentation; its events are still uncommitted.</summary>
    public static CatalogTour PublishedCaminoNorte()
    {
        var tour = DraftPresentedAsCaminoNorte();
        tour.Publish().IsSuccess.ShouldBeTrue();

        return tour;
    }
}
