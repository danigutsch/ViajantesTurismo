using EditPresentation = ViajantesTurismo.Management.Web.Components.Pages.Catalog.EditPresentation;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>Assertions on the catalog presentation edit page.</summary>
internal static class EditPresentationShouldExtensions
{
    /// <summary>Asserts the danger alert tells the reader the presentation could not be saved.</summary>
    public static void ShouldSayThePresentationCouldNotBeSaved(this IRenderedComponent<EditPresentation> cut)
    {
        cut.Find(".alert-danger").TextContent.ShouldContain("Catalog tour presentation could not be saved", StringComparison.Ordinal);
    }

    /// <summary>Asserts the success alert says the request was accepted and the reader should reload.</summary>
    public static void ShouldAskForAReload(this IRenderedComponent<EditPresentation> cut)
    {
        cut.Find(".alert-success").TextContent.ShouldContain("reload", StringComparison.OrdinalIgnoreCase);
    }
}
