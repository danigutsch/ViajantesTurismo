using Microsoft.Playwright;

namespace ViajantesTurismo.AppHost.Tests.Management.Browser;

/// <summary>
/// Asks the browser to load images and open a WebSocket from a page, and reports what the page's content security policy
/// did with each request. Requests to another origin are answered locally, so no probe leaves the machine.
/// </summary>
internal static class ContentSecurityPolicyProbe
{
    /// <summary>The path of one flag image that the site serves from its own copy of the flag stylesheet package.</summary>
    public const string FlagImagePath = "/lib/flag-icons/flags/4x3/pt.svg";

    /// <summary>The address of the same flag image on the content delivery network that the policy admitted before the site served it.</summary>
    public const string FormerFlagHostImage = "https://cdn.jsdelivr.net/gh/lipis/flag-icons@7.0.0/flags/4x3/pt.svg";

    /// <summary>The address of an image on an origin the policy does not name.</summary>
    public const string OtherOriginImage = "https://images.example.test/picture.svg";

    /// <summary>The address of a WebSocket on an origin the policy does not name.</summary>
    public const string OtherOriginSocket = "wss://socket.example.test/feed";

    /// <summary>The result of a request the policy admitted.</summary>
    public const string Loaded = "loaded";

    private const string Image = "<svg xmlns='http://www.w3.org/2000/svg' width='1' height='1'/>";

    private const string LoadImage = """
        address => new Promise(resolve => {
            let directive = null;
            document.addEventListener('securitypolicyviolation', event => {
                if (address.startsWith(event.blockedURI)) {
                    directive = event.violatedDirective;
                }
            });
            const image = new Image();
            image.onload = () => resolve('loaded');
            image.onerror = () => setTimeout(() => resolve(directive ?? 'failed'), 0);
            image.src = address;
        })
        """;

    private const string BackgroundImage = """
        element => /^url\("(.*)"\)$/.exec(getComputedStyle(element).backgroundImage)?.[1] ?? ''
        """;

    private const string OpenSocket = """
        address => new Promise(resolve => {
            document.addEventListener('securitypolicyviolation', event => {
                if (event.blockedURI.startsWith(new URL(address).origin)) {
                    resolve(event.violatedDirective);
                }
            });
            try {
                const socket = new WebSocket(address);
                socket.onerror = () => setTimeout(() => resolve('admitted'), 500);
            } catch {
                setTimeout(() => resolve('admitted'), 500);
            }
        })
        """;

    /// <summary>Answers every probe image request to another origin with a one-pixel image instead of the network.</summary>
    /// <param name="page">The page whose requests to answer.</param>
    public static async Task AnswerImagesLocally(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        foreach (var address in (string[])[FormerFlagHostImage, OtherOriginImage])
        {
            await page.RouteAsync(address, static route => route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "image/svg+xml", Body = Image }));
        }
    }

    /// <summary>Loads an image and returns <see cref="Loaded" />, or the policy directive that refused it.</summary>
    /// <param name="page">The page that loads the image.</param>
    /// <param name="address">The image address.</param>
    public static async Task<string> LoadImageFrom(IPage page, string address)
    {
        ArgumentNullException.ThrowIfNull(page);
        return await page.EvaluateAsync<string>(LoadImage, address);
    }

    /// <summary>Returns the address of the background image that the page's stylesheets give an element, or an empty string when it has none.</summary>
    /// <param name="page">The page that shows the element.</param>
    /// <param name="selector">The selector of the element.</param>
    public static async Task<string> BackgroundImageOf(IPage page, string selector)
    {
        ArgumentNullException.ThrowIfNull(page);
        return await page.Locator(selector).First.EvaluateAsync<string>(BackgroundImage);
    }

    /// <summary>Opens a WebSocket and returns the policy directive that refused it, or <c>admitted</c> when the policy let it through.</summary>
    /// <param name="page">The page that opens the socket.</param>
    /// <param name="address">The socket address.</param>
    public static async Task<string> OpenSocketTo(IPage page, string address)
    {
        ArgumentNullException.ThrowIfNull(page);
        return await page.EvaluateAsync<string>(OpenSocket, address);
    }
}
