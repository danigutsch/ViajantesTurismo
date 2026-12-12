using Microsoft.Playwright;
using SharedKernel.Testing.Playwright;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>A page in a browser engine other than the one the test run uses, closed with its browser.</summary>
internal sealed class OtherEnginePage : IAsyncDisposable
{
    private readonly IBrowser browser;
    private readonly PageDiagnostics diagnostics;

    private OtherEnginePage(IBrowser browser, IPage page)
    {
        this.browser = browser;
        Page = page;
        diagnostics = new PageDiagnostics(page);
    }

    /// <summary>Gets the page.</summary>
    public IPage Page
    {
        get;
    }

    /// <summary>Launches the engine and opens a blank page in it.</summary>
    /// <param name="playwright">The Playwright instance of the test.</param>
    /// <param name="engine">The Playwright name of the engine, from <see cref="OtherBrowserEngines" />.</param>
    public static async Task<OtherEnginePage> Open(IPlaywright playwright, string engine)
    {
        ArgumentNullException.ThrowIfNull(playwright);
        var browser = await playwright[engine].LaunchAsync();
        return new OtherEnginePage(browser, await browser.NewPageAsync());
    }

    /// <summary>Opens a Blazor page and waits until its circuit is interactive.</summary>
    /// <param name="address">The page address.</param>
    public async Task GotoInteractive(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        _ = await Page.GotoAsync(address.ToString(), new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded });
        await Page.WaitForBlazorInteractive(diagnostics);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync() => await browser.DisposeAsync();
}
