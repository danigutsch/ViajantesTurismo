using System.Net;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Assertions on an export the site did not send.</summary>
internal static class DispositionExportAssertions
{
    /// <summary>Asserts the browser is sent back to the history page with the reason <paramref name="code" />.</summary>
    public static void ShouldReturnToTheHistoryPage(this HttpResponseMessage response, string code)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.SeeOther);
        response.Headers.Location.ShouldNotBeNull().OriginalString.ShouldBe($"/operations/disposition-history?export={code}");
    }
}
