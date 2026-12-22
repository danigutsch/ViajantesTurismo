namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about how Catalog media is served.</summary>
internal static class HttpResponseMediaShouldExtensions
{
    /// <summary>Verifies that the response is not found and that no cache may store it.</summary>
    public static void ShouldNotServeMedia(this HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.ShouldNotBeStored();
    }

    /// <summary>Verifies that the response succeeded with the media type.</summary>
    public static void ShouldBeServedAs(this HttpResponseMessage response, string mediaType)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe(mediaType);
    }

    /// <summary>Verifies that the response serves the bytes with the media type, uncached and with sniffing disabled.</summary>
    public static async Task ShouldServeMedia(this HttpResponseMessage response, string mediaType, byte[] expectedContent)
    {
        var content = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        response.ShouldBeServedAs(mediaType);
        response.ShouldNotBeStored();
        response.Headers.GetValues("X-Content-Type-Options").ShouldHaveSingleItem().ShouldBe("nosniff");
        content.ShouldBe(expectedContent);
    }
}
