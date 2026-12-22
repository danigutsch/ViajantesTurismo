using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Assertions on the new tour page.</summary>
internal static class AddPageShouldExtensions
{
    /// <summary>Asserts that the error alert says the tour could not be created right now.</summary>
    public static void ShouldShowTheCreateFailure(this IRenderedComponent<Add> cut) =>
        cut.Find(".alert-danger").TextContent.ShouldContain("We couldn't create the tour right now. Please try again.", StringComparison.Ordinal);
}
