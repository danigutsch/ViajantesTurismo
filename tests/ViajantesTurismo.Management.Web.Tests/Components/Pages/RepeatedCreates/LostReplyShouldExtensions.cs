using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.RepeatedCreates;

/// <summary>Assertions on what a repeated create sent and showed.</summary>
internal static class LostReplyShouldExtensions
{
    /// <summary>Asserts that the saved record was never updated.</summary>
    public static void ShouldNotHaveUpdated(this LostReplyAdminApi api) =>
        api.Writes.ShouldNotContain(write => write.StartsWith("PUT", StringComparison.Ordinal));

    /// <summary>Asserts the two alerts of an update that failed: the failure and that the changes are still not saved.</summary>
    public static void ShouldHaveFailedToSave<TComponent>(this IRenderedComponent<TComponent> page, string notSavedYet)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        page.FindAll("[role='alert']").Select(alert => alert.TextContent.Trim())
            .ShouldBe(["We couldn't save your changes right now. Please try again.", notSavedYet]);

    /// <summary>Asserts that the notice says an earlier version was saved and links to it.</summary>
    /// <returns>The link of the notice.</returns>
    public static AngleSharp.Dom.IElement ShouldLinkToTheSavedVersion(this AngleSharp.Dom.IElement notice, string message, string href)
    {
        notice.TextContent.ShouldContain(message, StringComparison.Ordinal);
        var link = notice.QuerySelector("a").ShouldNotBeNull();
        link.GetAttribute("href").ShouldBe(href);
        return link;
    }
}
