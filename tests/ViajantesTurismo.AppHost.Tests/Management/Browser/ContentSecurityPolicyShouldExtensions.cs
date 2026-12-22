namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>Assertions on what <see cref="ContentSecurityPolicyProbe" /> observed in a Management Web page.</summary>
internal static class ContentSecurityPolicyShouldExtensions
{
    /// <summary>Asserts that the page opened sockets and that every one of them is the Blazor circuit of the site.</summary>
    /// <param name="sockets">The addresses of the sockets the page opened.</param>
    /// <param name="site">The address of the hosted Management Web.</param>
    public static void ShouldOnlyBeTheCircuitOf(this IReadOnlyCollection<string> sockets, Uri site)
    {
        ArgumentNullException.ThrowIfNull(sockets);
        ArgumentNullException.ThrowIfNull(site);
        sockets.ShouldNotBeEmpty();
        sockets.ShouldAllSatisfy(socket => socket.ShouldStartWith($"ws://{site.Authority}/_blazor", StringComparison.Ordinal));
    }

    /// <summary>Asserts that a flag image came from the site's own copy of the flag stylesheet package and loaded.</summary>
    /// <param name="address">The background image address the stylesheets gave the flag.</param>
    /// <param name="loadResult">The result of loading that address, from <see cref="ContentSecurityPolicyProbe.LoadImageFrom" />.</param>
    /// <param name="site">The address of the hosted Management Web.</param>
    public static void ShouldBeTheSitesFlag(this string address, string loadResult, Uri site)
    {
        ArgumentNullException.ThrowIfNull(site);
        address.ShouldBe(new Uri(site, ContentSecurityPolicyProbe.FlagImagePath).AbsoluteUri);
        loadResult.ShouldBe(ContentSecurityPolicyProbe.Loaded);
    }
}
