using SharedKernel.Testing.Http;
using ViajantesTurismo.Management.Web.Components.Pages.Privacy;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Privacy;

/// <summary>Assertions on the subject request page and what it sent.</summary>
internal static class SubjectRequestsShouldExtensions
{
    /// <summary>Asserts that the alert explains the outcome.</summary>
    public static void ShouldAlert(this IRenderedComponent<SubjectRequests> page, string message) =>
        page.Find("[role='alert']").TextContent.ShouldContain(message, StringComparison.Ordinal);

    /// <summary>Asserts that the requests section shows the text.</summary>
    public static void ShouldShowInRequests(this IRenderedComponent<SubjectRequests> page, string text) =>
        page.Find("section[aria-label='Requests']").TextContent.ShouldContain(text, StringComparison.Ordinal);

    /// <summary>Asserts that exactly one action was sent, to the given path.</summary>
    /// <returns>That request.</returns>
    public static CapturedHttpRequest ShouldHaveSentOneActionTo(this SubjectRequestsScenario scenario, string path)
    {
        var request = scenario.Actions.ShouldHaveSingleItem();
        request.Message.RequestUri.ShouldNotBeNull().AbsolutePath.ShouldBe(path);
        return request;
    }
}
