using System.Text.Json.Nodes;

namespace ViajantesTurismo.Catalog.Api.Tests.Contract;

/// <summary>Steps through an OpenAPI document and verifies that each step exists.</summary>
internal static class OpenApiShouldExtensions
{
    /// <summary>Verifies that the object has a member of that name and returns it.</summary>
    public static JsonNode ShouldHaveNode(this JsonNode parent, string name) =>
        parent.AsObject()[name].ShouldNotBeNull();

    /// <summary>Verifies that the object has an object member of that name and returns it.</summary>
    public static JsonObject ShouldHaveObject(this JsonNode parent, string name) =>
        parent.ShouldHaveNode(name).AsObject();

    /// <summary>Verifies that the object has a string member of that name and returns its value.</summary>
    public static string ShouldHaveString(this JsonNode parent, string name) =>
        parent.ShouldHaveNode(name).GetValue<string>();

    /// <summary>Verifies that the object has an array member of that name, whose items are strings, and returns them in order.</summary>
    public static string[] ShouldHaveStrings(this JsonNode parent, string name) =>
        [.. parent.ShouldHaveNode(name).AsArray().Select(item => item.ShouldNotBeNull().GetValue<string>())];
}
