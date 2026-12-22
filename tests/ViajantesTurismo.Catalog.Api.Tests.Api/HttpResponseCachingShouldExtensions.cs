namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about how a response may be cached.</summary>
internal static class HttpResponseCachingShouldExtensions
{
    /// <summary>Verifies that no cache may store the response.</summary>
    public static void ShouldNotBeStored(this HttpResponseMessage response)
    {
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
    }

    /// <summary>Verifies that neither current nor legacy caches may keep the response.</summary>
    public static void ShouldForbidCaching(this HttpResponseMessage response)
    {
        var cacheControl = response.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.NoStore.ShouldBeTrue();
        response.Headers.GetValues("Pragma").ShouldHaveSingleItem().ShouldBe("no-cache");
        var expires = response.Headers.NonValidated.TryGetValues("Expires", out var values)
            ? values
            : response.Content.Headers.NonValidated["Expires"];
        expires.ShouldHaveSingleItem().ShouldBe("Thu, 01 Jan 1970 00:00:00 GMT");
    }
}
