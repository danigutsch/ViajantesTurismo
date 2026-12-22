namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Payments;

/// <summary>Named expectations about the payment pages and the submissions they send.</summary>
internal static class PaymentPageShouldExtensions
{
    /// <summary>Asserts that every control matching the selector has exactly one label.</summary>
    public static void ShouldLabelEveryControl<TComponent>(this IRenderedComponent<TComponent> page, string controlSelector)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        foreach (var input in page.FindAll(controlSelector))
        {
            page.FindAll($"label[for='{input.Id}']").Count.ShouldBe(1);
        }
    }

    /// <summary>Asserts that the page withholds independent review and still offers the Verify action.</summary>
    public static void ShouldOfferVerifyWithoutIndependentReview<TComponent>(this IRenderedComponent<TComponent> page)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
    {
        PaymentPageAuthentication.ReviewButtons(page, "Independent review").ShouldBeEmpty();
        page.FindAll("button").Select(button => button.TextContent).ShouldContain("Verify");
    }

    /// <summary>Asserts that the page announces the unreadable staff directory as a status.</summary>
    public static void ShouldAnnounceTheStaffDirectoryIsUnavailable<TComponent>(this IRenderedComponent<TComponent> page)
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        page.Find("[data-staff-directory-unavailable]").GetAttribute("role").ShouldBe("status");

    /// <summary>Asserts that the two recorded submissions are one retry: same idempotency key and same payload.</summary>
    public static void ShouldBeARetryOfTheSameSubmission(this PaymentPageHttpScenario handler)
    {
        handler.Keys[0].ShouldBe(handler.Keys[1]);
        handler.Payloads[0].ShouldBe(handler.Payloads[1]);
    }
}
