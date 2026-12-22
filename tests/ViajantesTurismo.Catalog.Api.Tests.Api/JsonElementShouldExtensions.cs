using System.Text.Json;
using ViajantesTurismo.Resources;

namespace ViajantesTurismo.Catalog.Api.Tests.Api;

/// <summary>Assertions about the JSON body of a response.</summary>
internal static class JsonElementShouldExtensions
{
    /// <summary>Verifies that the problem body names the machine-readable code.</summary>
    public static void ShouldHaveProblemCode(this JsonElement problem, string expectedCode)
    {
        problem.GetProperty(ApiProblemCodes.ExtensionName).GetString().ShouldBe(expectedCode);
    }

    /// <summary>Verifies that the object has exactly the named properties, in any order.</summary>
    public static void ShouldHaveExactlyProperties(this JsonElement element, params string[] expectedNames)
    {
        var names = element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        names.ShouldBe([.. expectedNames.Order(StringComparer.Ordinal)]);
    }
}
