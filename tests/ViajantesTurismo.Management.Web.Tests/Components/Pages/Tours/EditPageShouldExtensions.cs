using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Edit = ViajantesTurismo.Management.Web.Components.Pages.Tours.Edit;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Tours;

/// <summary>Assertions on the tour edit page and on the tour it saved.</summary>
internal static class EditPageShouldExtensions
{
    /// <summary>Waits until the page reports that the tour was updated.</summary>
    public static async Task ShouldEventuallyShowTheTourUpdated(this IRenderedComponent<Edit> cut) =>
        await cut.WaitForAssertionAsync(() => cut.Markup.ShouldContain("Tour updated successfully!", StringComparison.Ordinal));

    /// <summary>Asserts that the API stores the only tour under the name.</summary>
    public static void ShouldHaveStoredTourNamed(this LostReplyAdminApi api, string name) =>
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe(name);
}
