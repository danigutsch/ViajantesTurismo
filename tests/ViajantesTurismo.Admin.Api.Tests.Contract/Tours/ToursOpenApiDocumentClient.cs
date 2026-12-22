using System.Text.Json;

using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Tours;

/// <summary>
/// Reads the tours OpenAPI artifacts and maps the consumer-owned slice.
/// </summary>
internal static class ToursOpenApiDocumentClient
{
    /// <summary>The route of the tours collection.</summary>
    public const string RoutePrefix = "/api/v1/tours";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads the canonical tours OpenAPI document.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The document as the consumer reads it.</returns>
    public static async Task<ToursOpenApiDocumentDto> GetDocument(CancellationToken ct)
        => await ReadDocument(GetCanonicalDocumentPath(), ct);

    /// <summary>
    /// Reads the build-time generated tours OpenAPI document used for
    /// generated-vs-canonical compatibility validation.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The generated document as the consumer reads it.</returns>
    public static async Task<ToursOpenApiDocumentDto> GetGeneratedDocument(CancellationToken ct)
        => await ReadDocument(GetGeneratedDocumentPath(), ct);

    /// <summary>
    /// Maps the subset of the document that this consumer relies on; whatever the document lacks maps to null.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The mapped tours OpenAPI contract slice.</returns>
    public static ToursOpenApiContractDto ToContract(this ToursOpenApiDocumentDto document)
    {
        var tours = PathOf(document, RoutePrefix);
        var tourById = PathOf(document, $"{RoutePrefix}/{{id}}");
        var optionsSearch = PathOf(document, $"{RoutePrefix}/options/search");
        var page = PathOf(document, $"{RoutePrefix}/page");

        return new ToursOpenApiContractDto(
            document.OpenApi,
            document.Info?.Title,
            tourById?.Get?.OperationId,
            SchemaReferenceOf(tours?.Post),
            SchemaReferenceOf(tourById?.Put),
            optionsSearch?.Post?.OperationId,
            SchemaReferenceOf(optionsSearch?.Post),
            page?.Get?.OperationId);
    }

    private static ToursOpenApiPathDto? PathOf(ToursOpenApiDocumentDto document, string route) =>
        document.Paths?.GetValueOrDefault(route);

    private static string? SchemaReferenceOf(ToursOpenApiOperationDto? operation) =>
        operation?.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;

    private static async Task<ToursOpenApiDocumentDto> ReadDocument(string documentPath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(documentPath);
        return await JsonSerializer.DeserializeAsync<ToursOpenApiDocumentDto>(stream, SerializerOptions, ct)
            ?? throw new InvalidOperationException($"The tours OpenAPI document '{documentPath}' is empty.");
    }

    private static string GetCanonicalDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", "tours.openapi.json");

    private static string GetGeneratedDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", ".generated", "ViajantesTurismo.Admin.Api_tours.json");
}
