using SharedKernel.Testing.Playwright;
using Microsoft.Playwright;
using ViajantesTurismo.AppHost.Tests.Admin.System.Infrastructure.Helpers;
using static Microsoft.Playwright.Assertions;

namespace ViajantesTurismo.AppHost.Tests.Admin.System.Shared;

public static class NotFoundPageTestHelpers
{
    /// <summary>Expects the open page to be a not-found page with the message and a link back.</summary>
    /// <param name="page">The page that was navigated to the missing resource.</param>
    /// <param name="message">The not-found message.</param>
    /// <param name="backLink">The name of the link back to the list.</param>
    public static async Task ShouldShowNotFound(IPage page, string message, string backLink)
    {
        ArgumentNullException.ThrowIfNull(page);

        await Expect(page.GetByText(message)).ToBeVisibleAsync();
        await Expect(page.GetLink(backLink)).ToBeVisibleAsync();
    }

    /// <summary>Expects the open page to be a not-found page with the message and a link back, and without an action link.</summary>
    /// <param name="page">The page that was navigated to the missing resource.</param>
    /// <param name="message">The not-found message.</param>
    /// <param name="backLink">The name of the link back to the list.</param>
    /// <param name="hiddenActionLink">The name of the action link that must not show.</param>
    public static async Task ShouldShowNotFoundWithoutAction(
        IPage page,
        string message,
        string backLink,
        string hiddenActionLink)
    {
        ArgumentNullException.ThrowIfNull(page);

        await ShouldShowNotFound(page, message, backLink);
        await Expect(page.GetLink(hiddenActionLink)).Not.ToBeVisibleAsync();
    }
}
