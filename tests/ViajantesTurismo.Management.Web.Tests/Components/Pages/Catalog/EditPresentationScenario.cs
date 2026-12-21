using EditPresentation = ViajantesTurismo.Management.Web.Components.Pages.Catalog.EditPresentation;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Named starting states of the presentation editor.</summary>
internal static class EditPresentationScenario
{
    /// <summary>Lists one unpublished tour.</summary>
    public static CatalogTourDto ListDraftTour(this FakeCatalogToursApiClient api) =>
        api.List(IndexPageTestsHelpers.CreateTour("TOUR-1", "Draft Tour", "draft-tour", isPublished: false));

    /// <summary>Lists one published tour.</summary>
    public static CatalogTourDto ListPublishedTour(this FakeCatalogToursApiClient api) =>
        api.List(IndexPageTestsHelpers.CreateTour("TOUR-1", "Published Tour", "published-tour", isPublished: true));

    /// <summary>Renders the editor for <paramref name="tour" /> and waits until <paramref name="shown" />, by default its title, is on the page.</summary>
    public static IRenderedComponent<EditPresentation> OpenPresentationEditor(this BunitContext context, CatalogTourDto tour, string? shown = null)
    {
        var cut = context.Render<EditPresentation>(parameters => parameters.Add(component => component.Id, tour.Id));
        cut.WaitForState(() => cut.Markup.Contains(shown ?? tour.Title, StringComparison.Ordinal));
        return cut;
    }

    private static CatalogTourDto List(this FakeCatalogToursApiClient api, CatalogTourDto tour)
    {
        api.Tours = [tour];
        return tour;
    }
}
