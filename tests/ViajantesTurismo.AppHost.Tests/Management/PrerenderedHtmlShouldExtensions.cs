namespace ViajantesTurismo.AppHost.Tests.Management;

/// <summary>Assertions on the HTML a Management page returns before its interactive circuit starts.</summary>
internal static class PrerenderedHtmlShouldExtensions
{
    /// <summary>Asserts that <paramref name="html" /> carries the Blazor component markers of a prerendered interactive page.</summary>
    public static void ShouldBePrerendered(this string html) =>
        html.ShouldContain("<!--Blazor:", StringComparison.Ordinal);
}
