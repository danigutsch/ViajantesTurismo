using System.Text.Json;

using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Bookings;

/// <summary>
/// Reads the bookings OpenAPI artifacts and maps the consumer-owned slice.
/// </summary>
internal static class BookingsOpenApiDocumentClient
{
    /// <summary>The route of the bookings collection.</summary>
    public const string RoutePrefix = "/api/v1/bookings";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reads the canonical bookings OpenAPI document.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The document as the consumer reads it.</returns>
    public static async Task<BookingsOpenApiDocumentDto> GetDocument(CancellationToken ct)
        => await ReadDocument(GetCanonicalDocumentPath(), ct);

    /// <summary>
    /// Reads the build-time generated bookings OpenAPI document used for
    /// generated-vs-canonical compatibility validation.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The generated document as the consumer reads it.</returns>
    public static async Task<BookingsOpenApiDocumentDto> GetGeneratedDocument(CancellationToken ct)
        => await ReadDocument(GetGeneratedDocumentPath(), ct);

    /// <summary>
    /// Maps the subset of the document that this consumer relies on; whatever the document lacks maps to null.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The mapped bookings OpenAPI contract slice.</returns>
    public static BookingsOpenApiContractDto ToContract(this BookingsOpenApiDocumentDto document)
    {
        var bookings = PathOf(document, RoutePrefix);
        var bookingPage = PathOf(document, $"{RoutePrefix}/page");
        var bookingById = PathOf(document, $"{RoutePrefix}/{{id}}");
        var discount = PathOf(document, $"{RoutePrefix}/{{id}}/discount");
        var details = PathOf(document, $"{RoutePrefix}/{{id}}/details");
        var notes = PathOf(document, $"{RoutePrefix}/{{id}}/notes");
        var confirm = PathOf(document, $"{RoutePrefix}/{{id}}/confirm");
        var cancel = PathOf(document, $"{RoutePrefix}/{{id}}/cancel");
        var complete = PathOf(document, $"{RoutePrefix}/{{id}}/complete");
        var tourPage = PathOf(document, $"{RoutePrefix}/tour/{{tourId}}/page");
        var customerPage = PathOf(document, $"{RoutePrefix}/customer/{{customerId}}/page");

        return new BookingsOpenApiContractDto(
            document.OpenApi,
            document.Info?.Title,
            bookingPage?.Get?.OperationId,
            bookingById?.Get?.OperationId,
            bookings?.Post?.OperationId,
            RequestSchemaReferenceOf(bookings?.Post),
            bookingById?.Delete?.OperationId,
            tourPage?.Get?.OperationId,
            customerPage?.Get?.OperationId,
            discount?.Put?.OperationId,
            RequestSchemaReferenceOf(discount?.Put),
            details?.Put?.OperationId,
            RequestSchemaReferenceOf(details?.Put),
            notes?.Patch?.OperationId,
            RequestSchemaReferenceOf(notes?.Patch),
            confirm?.Post?.OperationId,
            cancel?.Post?.OperationId,
            complete?.Post?.OperationId);
    }

    private static BookingsOpenApiPathDto? PathOf(BookingsOpenApiDocumentDto document, string route) =>
        document.Paths?.GetValueOrDefault(route);

    private static string? RequestSchemaReferenceOf(BookingsOpenApiOperationDto? operation) =>
        operation?.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;

    private static async Task<BookingsOpenApiDocumentDto> ReadDocument(string documentPath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(documentPath);
        return await JsonSerializer.DeserializeAsync<BookingsOpenApiDocumentDto>(stream, SerializerOptions, ct)
            ?? throw new InvalidOperationException($"The bookings OpenAPI document '{documentPath}' is empty.");
    }

    private static string GetCanonicalDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", "bookings.openapi.json");

    private static string GetGeneratedDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", ".generated", "ViajantesTurismo.Admin.Api_bookings.json");
}
