namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>
/// Names the browser engines beside Chromium and reports which of them the caller selected for a run. The engines are
/// optional: a run selects them with <c>VT_BROWSER_ENGINES</c> after installing their pinned Playwright builds.
/// </summary>
public static class OtherBrowserEngines
{
    /// <summary>The Playwright name of the Firefox engine.</summary>
    public const string Firefox = "firefox";

    /// <summary>The Playwright name of the WebKit engine.</summary>
    public const string WebKit = "webkit";

    /// <summary>The reason a test of an engine the run did not select reports.</summary>
    public const string Setup = "Set VT_BROWSER_ENGINES as documented in docs/security/security-baseline.md.";

    private const string SelectionVariable = "VT_BROWSER_ENGINES";

    /// <summary>Gets whether the run selected Firefox.</summary>
    public static bool FirefoxSelected => IsSelected(Firefox);

    /// <summary>Gets whether the run selected WebKit.</summary>
    public static bool WebKitSelected => IsSelected(WebKit);

    private static bool IsSelected(string engine) =>
        (Environment.GetEnvironmentVariable(SelectionVariable) ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(engine, StringComparer.OrdinalIgnoreCase);
}
