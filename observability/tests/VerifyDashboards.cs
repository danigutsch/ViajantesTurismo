#:package Microsoft.Playwright
#:package PandaBear.SharedKernel.Documentation
#:property TreatWarningsAsErrors=false
#:property PublishAot=false
#:property JsonSerializerIsReflectionEnabledByDefault=true

// Renders every dashboard of a running Grafana in headless Chromium and fails when a panel that must carry
// data shows "No data" or a query error. The dashboards come from Grafana's search API, so the dashboards
// that SharedKernel.Aspire.Hosting.Grafana ships are rendered next to the dashboards of this repository.
// Screenshots are written for human review.
//
// Run: dotnet run observability/tests/VerifyDashboards.cs -- <grafanaUrl> <outputDirectory>
// Optional Basic credentials come from GRAFANA_USER and GRAFANA_PASSWORD and are only sent over https or loopback.

using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using SharedKernel.Documentation;

if (args.Length != 2
    || !Uri.TryCreate(args[0], UriKind.Absolute, out var grafanaUri)
    || grafanaUri.Scheme is not ("http" or "https"))
{
    await Console.Error.WriteLineAsync("Usage: dotnet run observability/tests/VerifyDashboards.cs -- <http(s)://grafana-host:port> <outputDirectory>").ConfigureAwait(false);
    return 2;
}

var grafana = grafanaUri.ToString().TrimEnd('/');
var output = Directory.CreateDirectory(args[1]).FullName;

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
var user = Environment.GetEnvironmentVariable("GRAFANA_USER");
var password = Environment.GetEnvironmentVariable("GRAFANA_PASSWORD");
if (!string.IsNullOrEmpty(user) && (grafanaUri.Scheme == "https" || grafanaUri.IsLoopback))
{
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
        "Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}")));
}

using var search = JsonDocument.Parse(await http.GetStringAsync(new Uri($"{grafana}/api/search?type=dash-db&limit=5000")).ConfigureAwait(false));
var uids = search.RootElement.EnumerateArray()
    .Select(entry => entry.GetProperty("uid").GetString()!)
    .Order(StringComparer.Ordinal)
    .ToArray();
if (uids.Length == 0)
{
    await Console.Error.WriteLineAsync("Grafana lists no dashboards.").ConfigureAwait(false);
    return 2;
}

using var playwright = await Playwright.CreateAsync().ConfigureAwait(false);
var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).ConfigureAwait(false);
await using var browserScope = browser.ConfigureAwait(false);
var page = await browser.NewPageAsync(new BrowserNewPageOptions { ViewportSize = new ViewportSize { Width = 1600, Height = 4200 } }).ConfigureAwait(false);

var failures = new List<string>();

foreach (var uid in uids)
{
    using var document = JsonDocument.Parse(await http.GetStringAsync(new Uri($"{grafana}/api/dashboards/uid/{Uri.EscapeDataString(uid)}")).ConfigureAwait(false));
    var root = document.RootElement.GetProperty("dashboard");
    var mustHaveData = root.GetProperty("panels").EnumerateArray()
        .Where(p => p.GetProperty("type").GetString() is not ("text" or "row")
            && (p.TryGetProperty("verify", out var v) ? v.GetString() : "data") == "data")
        .Select(p => p.GetProperty("title").GetString()!)
        .ToHashSet(StringComparer.Ordinal);

    await page.GotoAsync($"{grafana}/d/{uid}?orgId=1&from=now-1h&to=now&kiosk").ConfigureAwait(false);
    await page.WaitForLoadStateAsync(LoadState.NetworkIdle).ConfigureAwait(false);
    await page.WaitForTimeoutAsync(6000).ConfigureAwait(false);
    await page.ScreenshotAsync(new PageScreenshotOptions { Path = Path.Combine(output, $"{uid}.png"), FullPage = false }).ConfigureAwait(false);

    var states = await page.EvaluateAsync<JsonElement>("""
        () => [...document.querySelectorAll('[data-testid^="data-testid Panel header"]')].map(h => {
            const title = h.getAttribute('data-testid').replace('data-testid Panel header ', '');
            const panel = h.closest('[data-panelid]') ?? h.parentElement?.parentElement ?? h;
            const text = panel.innerText ?? '';
            const noData = /No data|No logs found/i.test(text);
            const drawn = noData || !!panel.querySelector('canvas, table, [role="row"], [class*="logs"]') || text.trim().length > title.length + 8;
            return { title, drawn, noData, error: !!panel.querySelector('[data-testid="data-testid Panel status error"]') };
        })
        """).ConfigureAwait(false);

    var observations = states.EnumerateArray().Select(state => new GrafanaPanelObservation(
        state.GetProperty("title").GetString()!,
        state.GetProperty("drawn").GetBoolean(),
        state.GetProperty("noData").GetBoolean(),
        state.GetProperty("error").GetBoolean()));
    foreach (var result in GrafanaVerification.CheckPanels(mustHaveData, observations))
    {
        if (result.Observation is { } observation)
        {
            await Console.Out.WriteLineAsync($"{(result.Passed ? "ok  " : "FAIL")} {uid}/{result.Title} drawn={observation.Drawn} noData={observation.NoData} error={observation.QueryError}").ConfigureAwait(false);
        }
        else
        {
            await Console.Out.WriteLineAsync($"FAIL {uid}/{result.Title} panel not rendered").ConfigureAwait(false);
        }

        if (!result.Passed)
        {
            failures.Add($"{uid}/{result.Title}");
        }
    }
}

await Console.Out.WriteLineAsync(failures.Count == 0 ? "All dashboards rendered with data." : $"{failures.Count} panel(s) failed.").ConfigureAwait(false);
return failures.Count == 0 ? 0 : 1;
