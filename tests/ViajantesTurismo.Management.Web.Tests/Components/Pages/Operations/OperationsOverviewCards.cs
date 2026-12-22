using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Reads and asserts the cards of the operations overview by their heading.</summary>
internal static class OperationsOverviewCards
{
    /// <summary>Reads the trimmed values of one card.</summary>
    public static string[] CardValues(this IRenderedComponent<OperationsOverview> overview, string heading) =>
        [.. overview.FindAll($"[aria-labelledby='{heading}'] dd").Select(value => value.TextContent.Trim())];

    /// <summary>Asserts every value of one card, in order.</summary>
    public static void ShouldShowCardValues(this IRenderedComponent<OperationsOverview> overview, string heading, params string[] values) =>
        overview.CardValues(heading).ShouldBe(values);

    /// <summary>Asserts the leading value of one card.</summary>
    public static void ShouldShowCount(this IRenderedComponent<OperationsOverview> overview, string heading, string count) =>
        overview.Find($"[aria-labelledby='{heading}'] dd").TextContent.ShouldBe(count);

    /// <summary>Asserts where the link of one card leads.</summary>
    public static void ShouldLinkCard(this IRenderedComponent<OperationsOverview> overview, string heading, string href) =>
        overview.Find($"[aria-labelledby='{heading}'] a").GetAttribute("href").ShouldBe(href);
}
