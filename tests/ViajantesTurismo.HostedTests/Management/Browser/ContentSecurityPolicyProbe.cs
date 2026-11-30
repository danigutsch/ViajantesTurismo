using Microsoft.Playwright;

namespace ViajantesTurismo.HostedTests.Management.Browser;

/// <summary>
/// Asks the browser to load images and open a WebSocket from a page, and reports what the page's content security policy
/// did with each request. Image requests are answered locally, so no probe leaves the machine.
/// </summary>
internal static class ContentSecurityPolicyProbe
{
    /// <summary>The address of one flag image of the stylesheet pinned in <c>App.razor</c>.</summary>
    public const string FlagImage = "https://cdn.jsdelivr.net/gh/lipis/flag-icons@7.0.0/flags/4x3/pt.svg";

    /// <summary>The address of an image on the flag host outside the pinned flag folder.</summary>
    public const string OtherPackageImage = "https://cdn.jsdelivr.net/gh/example/other@1.0.0/image.svg";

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

    /// <summary>Answers every probe image request with a one-pixel image instead of the network.</summary>
    /// <param name="page">The page whose requests to answer.</param>
    public static async Task AnswerImagesLocally(IPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        foreach (var address in (string[])[FlagImage, OtherPackageImage, OtherOriginImage])
        {
            await page.RouteAsync(address, static route => route.FulfillAsync(new RouteFulfillOptions { Status = 200, ContentType = "image/svg+xml", Body = Image }));
        }
    }

    /// <summary>Loads an image and returns <see cref="Loaded" />, or the policy directive that refused it.</summary>
    /// <param name="page">The page that loads the image.</param>
    /// <param name="address">The image address.</param>
    public static Task<string> LoadImageFrom(IPage page, string address)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.EvaluateAsync<string>(LoadImage, address);
    }

    /// <summary>Opens a WebSocket and returns the policy directive that refused it, or <c>admitted</c> when the policy let it through.</summary>
    /// <param name="page">The page that opens the socket.</param>
    /// <param name="address">The socket address.</param>
    public static Task<string> OpenSocketTo(IPage page, string address)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.EvaluateAsync<string>(OpenSocket, address);
    }
}
