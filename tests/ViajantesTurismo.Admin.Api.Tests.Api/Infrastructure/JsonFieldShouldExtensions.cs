using System.Text.Json;

namespace ViajantesTurismo.Admin.Api.Tests.Api.Infrastructure;

/// <summary>Names what a test expects of the members of a JSON object.</summary>
internal static class JsonFieldShouldExtensions
{
    /// <summary>Asserts that the object has exactly the named members, in any order.</summary>
    /// <param name="element">The JSON object.</param>
    /// <param name="expectedNames">The member names the object must have, in ordinal order.</param>
    public static void ShouldHaveExactlyTheFields(this JsonElement element, params string[] expectedNames)
    {
        var fields = element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();

        fields.ShouldBe(expectedNames);
    }
}
