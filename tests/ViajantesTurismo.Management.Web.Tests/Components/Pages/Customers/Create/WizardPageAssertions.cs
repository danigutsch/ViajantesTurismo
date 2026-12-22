using Microsoft.AspNetCore.Components;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Customers.Create;

/// <summary>Assertions about the customer creation wizard pages.</summary>
internal static class WizardPageAssertions
{
    /// <summary>Waits until the page navigated to an address that ends with the path.</summary>
    public static async Task ShouldNavigateTo<TPage>(this IRenderedComponent<TPage> cut, NavigationManager navigation, string path)
        where TPage : IComponent =>
        await cut.WaitForAssertionAsync(() => navigation.Uri.ShouldEndWith(path, StringComparison.Ordinal));

    /// <summary>Asserts the page tells the user to complete all steps before submitting.</summary>
    public static void ShouldWarnThatStepsAreIncomplete<TPage>(this IRenderedComponent<TPage> cut)
        where TPage : IComponent =>
        cut.Markup.ShouldContain("Please complete all steps before submitting.", StringComparison.Ordinal);

    /// <summary>Waits until the alert says the customer was not created, without the text of the server.</summary>
    public static async Task ShouldShowSafeCreateFailure<TPage>(this IRenderedComponent<TPage> cut, string serverText)
        where TPage : IComponent =>
        await cut.WaitForAssertionAsync(() =>
        {
            var alert = cut.Find(".alert.alert-danger");
            alert.TextContent.ShouldContain("We couldn't create the customer right now. Please try again.", StringComparison.Ordinal);
            alert.TextContent.ShouldNotContain(serverText, StringComparison.Ordinal);
        });
}
