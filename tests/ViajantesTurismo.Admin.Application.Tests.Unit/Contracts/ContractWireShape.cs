using System.Text.Json;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Contracts;

/// <summary>Reads the member names a contract puts on the wire.</summary>
internal static class ContractWireShape
{
    /// <summary>Follows a slash-separated path of property names and array indexes from the root.</summary>
    public static JsonElement At(JsonElement root, string path)
    {
        var current = root;
        foreach (var segment in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            current = int.TryParse(segment, out var index) ? current[index] : current.GetProperty(segment);
        }

        return current;
    }

    /// <summary>Returns the property names of a JSON object in wire order, separated by commas.</summary>
    public static string Names(JsonElement element) => string.Join(',', element.EnumerateObject().Select(property => property.Name));
}
