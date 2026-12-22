using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using Add = ViajantesTurismo.Management.Web.Components.Pages.Tours.Add;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Assertions on the tour form after a repeated create.</summary>
internal static class TourRepeatedCreateShouldExtensions
{
    /// <summary>Asserts that the form reports the tour as created.</summary>
    public static void ShouldShowTheTourCreated(this IRenderedComponent<Add> cut) =>
        cut.Markup.ShouldContain("Tour created successfully!", StringComparison.Ordinal);

    /// <summary>Asserts that the only saved tour has the name.</summary>
    public static void ShouldHaveStoredTheName(this LostReplyAdminApi api, string name) =>
        api.OnlyRecord()["name"].ShouldNotBeNull().GetValue<string>().ShouldBe(name);
}
