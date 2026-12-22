namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Assertions on the responses of the Catalog API.</summary>
internal static class CatalogResponseShouldExtensions
{
    /// <summary>Asserts that the response tells caches not to store it.</summary>
    public static void ShouldForbidCaching(this HttpResponseMessage response) =>
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
}
