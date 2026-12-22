using System.Text.Json;

using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Customers;

/// <summary>
/// Reads the customers OpenAPI artifacts and maps the consumer-owned slice.
/// </summary>
internal static class CustomersOpenApiDocumentClient
{
    /// <summary>The route of the customers collection.</summary>
    public const string RoutePrefix = "/api/v1/customers";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads the canonical customers OpenAPI document.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The document as the consumer reads it.</returns>
    public static async Task<CustomersOpenApiDocumentDto> GetDocument(CancellationToken ct)
        => await ReadDocument(GetCanonicalDocumentPath(), ct);

    /// <summary>
    /// Reads the build-time generated customers OpenAPI document used for
    /// generated-vs-canonical compatibility validation.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The generated document as the consumer reads it.</returns>
    public static async Task<CustomersOpenApiDocumentDto> GetGeneratedDocument(CancellationToken ct)
        => await ReadDocument(GetGeneratedDocumentPath(), ct);

    /// <summary>
    /// Maps the subset of the document that this consumer relies on; whatever the document lacks maps to null.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The mapped customers OpenAPI contract slice.</returns>
    public static CustomersOpenApiContractDto ToContract(this CustomersOpenApiDocumentDto document)
    {
        var customers = PathOf(document, RoutePrefix);
        var customerPage = PathOf(document, $"{RoutePrefix}/page");
        var optionsSearch = PathOf(document, $"{RoutePrefix}/options/search");
        var customerById = PathOf(document, $"{RoutePrefix}/{{id}}");
        var import = PathOf(document, $"{RoutePrefix}/import");
        var commitImport = PathOf(document, $"{RoutePrefix}/import/commit");

        return new CustomersOpenApiContractDto(
            document.OpenApi,
            document.Info?.Title,
            customerPage?.Get?.OperationId,
            optionsSearch?.Post?.OperationId,
            JsonSchemaReferenceOf(optionsSearch?.Post),
            customerById?.Get?.OperationId,
            customers?.Post?.OperationId,
            JsonSchemaReferenceOf(customers?.Post),
            customerById?.Put?.OperationId,
            JsonSchemaReferenceOf(customerById?.Put),
            import?.Post?.OperationId,
            ExtractImportCustomersSchemaReference(import?.Post?.RequestBody?.Content?.MultipartFormData?.Schema),
            commitImport?.Post?.OperationId,
            ExtractCommitImportSchemaToken(commitImport?.Post?.RequestBody?.Content?.MultipartFormData?.Schema));
    }

    private static CustomersOpenApiPathDto? PathOf(CustomersOpenApiDocumentDto document, string route) =>
        document.Paths?.GetValueOrDefault(route);

    private static string? JsonSchemaReferenceOf(CustomersOpenApiOperationDto? operation) =>
        operation?.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;

    private static string? ExtractImportCustomersSchemaReference(CustomersOpenApiSchemaDto? schema)
    {
        if (schema?.Reference is not null)
        {
            return schema.Reference;
        }

        if (schema?.Properties is not null &&
            schema.Properties.TryGetValue("file", out var fileProperty) &&
            !string.IsNullOrWhiteSpace(fileProperty.Reference))
        {
            return fileProperty.Reference;
        }

        return null;
    }

    private static string? ExtractCommitImportSchemaToken(CustomersOpenApiSchemaDto? schema)
    {
        if (schema?.Properties is null)
        {
            return null;
        }

        var hasFilePart = schema.Properties.ContainsKey("file");
        var hasConflictResolutionPart = schema.Properties.ContainsKey("conflictResolutions");

        return hasFilePart && hasConflictResolutionPart
            ? "multipart-object-properties:file+conflictResolutions"
            : null;
    }

    private static async Task<CustomersOpenApiDocumentDto> ReadDocument(string documentPath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(documentPath);
        return await JsonSerializer.DeserializeAsync<CustomersOpenApiDocumentDto>(stream, SerializerOptions, ct)
            ?? throw new InvalidOperationException($"The customers OpenAPI document '{documentPath}' is empty.");
    }

    private static string GetCanonicalDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", "customers.openapi.json");

    private static string GetGeneratedDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", ".generated", "ViajantesTurismo.Admin.Api_customers.json");
}
