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
}
