using System.Text.Json;
using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Documents;

/// <summary>Reads the document read-model schema from the canonical Admin OpenAPI artifacts.</summary>
internal static class DocumentsOpenApiDocumentSchema
{
    /// <summary>
    /// Reads the declared type of a <c>GetDocumentDto</c> property from a canonical artifact, and whether the schema
    /// requires the property.
    /// </summary>
    /// <param name="artifact">The artifact file name under the canonical OpenAPI folder.</param>
    /// <param name="property">The JSON property name.</param>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The declared type, or null when the schema does not declare the property, and whether it is required.</returns>
    public static async Task<(string? Type, bool Required)> ReadDocumentProperty(string artifact, string property, CancellationToken ct)
    {
        var path = Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", artifact);
        await using var stream = File.OpenRead(path);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var schema = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("GetDocumentDto");
        var required = schema.GetProperty("required").EnumerateArray().Any(name => name.GetString() == property);
        return schema.GetProperty("properties").TryGetProperty(property, out var declared)
            ? (declared.GetProperty("type").GetString(), required)
            : (null, required);
    }
}
