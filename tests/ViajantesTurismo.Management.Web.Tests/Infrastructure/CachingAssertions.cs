namespace ViajantesTurismo.Management.Web.Tests.Infrastructure;

/// <summary>Assertions on whether a response may be cached.</summary>
internal static class CachingAssertions
{
    /// <summary>Asserts the response carries <c>Cache-Control: no-store</c>.</summary>
    public static void ShouldNotBeStored(this HttpResponseMessage response) =>
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

    /// <summary>Asserts every header that forbids caching: no-store, the no-cache pragma and an expiry in the past.</summary>
    public static void ShouldForbidAllCaching(this HttpResponseMessage response)
    {
        response.ShouldNotBeStored();
        response.Headers.Pragma.ShouldContain(header => string.Equals(header.Name, "no-cache", StringComparison.OrdinalIgnoreCase));
        response.Content.Headers.GetValues("Expires").ShouldBe(["Thu, 01 Jan 1970 00:00:00 GMT"]);
    }
}
