using System.Text.Json;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Operations;

/// <summary>Assertions on the operations responses of the Admin API.</summary>
internal static class OperationsResponseShouldExtensions
{
    /// <summary>Asserts that the response tells caches not to store it.</summary>
    public static void ShouldNotBeStored(this HttpResponseMessage response) =>
        response.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

    /// <summary>Asserts that the object has exactly the named properties, listed in ordinal order.</summary>
    public static void ShouldHaveExactlyProperties(this JsonElement element, string[] names) =>
        element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray()
            .ShouldBe(names);
}
