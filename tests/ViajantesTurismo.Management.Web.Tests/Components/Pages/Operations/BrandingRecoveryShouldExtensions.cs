using ViajantesTurismo.Management.Web.Components.Pages.Operations;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Assertions on the Branding recovery page.</summary>
internal static class BrandingRecoveryShouldExtensions
{
    /// <summary>Asserts that the session is told recovery is unavailable and cannot begin one.</summary>
    public static void ShouldBeDeniedRecovery(this IRenderedComponent<BrandingRecovery> page)
    {
        page.Find("[role='alert']").TextContent.ShouldBe("Branding recovery is unavailable for this session.");
        page.FindAll("section[aria-label='Begin recovery']").ShouldBeEmpty();
    }

    /// <summary>Asserts that a confirmation with an unknown outcome offers to resend and nothing else was disabled.</summary>
    public static void ShouldOfferToResend(this IRenderedComponent<BrandingRecovery> page)
    {
        page.WaitForAssertion(() => page.Find("[role='alert']").TextContent
            .ShouldBe("The request outcome is unknown. You can resend the same confirmed request."));
        page.FindAll("button").ShouldHaveSingleItem(button => button.TextContent.Trim() == "Resend same request").HasAttribute("disabled").ShouldBeFalse();
    }
}
