using System.Net;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

/// <summary>Assertions on a file download response.</summary>
internal static class DownloadAssertions
{
    /// <summary>Asserts the download was refused with <paramref name="status" />, sends no file and may not be cached.</summary>
    public static void ShouldRefuseTheDownload(this HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        response.ShouldNotBeStored();
        response.Content.Headers.ContentDisposition.ShouldBeNull();
    }

    /// <summary>Asserts the response delivers a JSON file as an attachment named <paramref name="fileName" /> that the browser may not sniff.</summary>
    public static void ShouldBeAJsonAttachment(this HttpResponseMessage response, string fileName)
    {
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/json");
        var attachment = response.Content.Headers.ContentDisposition.ShouldNotBeNull();
        attachment.DispositionType.ShouldBe("attachment");
        attachment.FileNameStar.ShouldBe(fileName);
    }
}
