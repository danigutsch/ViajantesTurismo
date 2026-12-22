namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Endpoints;

/// <summary>Named expectations for the caching and polling headers of Catalog responses.</summary>
internal static class CatalogResponseAssertions
{
    /// <summary>Expects the response to forbid storing it in any cache.</summary>
    public static void ShouldNotBeCached(this HttpResponseMessage response) =>
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

    /// <summary>Expects the response not to forbid caching.</summary>
    public static void ShouldAllowCaching(this HttpResponseMessage response) =>
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeFalse();

    /// <summary>Expects an accepted response that points to the resource to poll.</summary>
    public static void ShouldBeAcceptedAt(this HttpResponseMessage response, Uri location)
    {
        response.StatusCode.ShouldBe(System.Net.HttpStatusCode.Accepted);
        response.Headers.Location.ShouldBe(location);
    }
}
