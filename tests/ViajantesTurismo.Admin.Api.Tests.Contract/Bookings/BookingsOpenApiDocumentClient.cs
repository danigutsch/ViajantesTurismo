using System.Text.Json;

using ViajantesTurismo.Admin.Api.Tests.Contract.Infrastructure;

namespace ViajantesTurismo.Admin.Api.Tests.Contract.Bookings;

/// <summary>
/// Reads the canonical bookings OpenAPI artifact and maps the consumer-owned slice.
/// </summary>
internal static class BookingsOpenApiDocumentClient
{
    private const string RoutePrefix = "/api/v1/bookings";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Retrieves the subset of the canonical bookings OpenAPI contract that this consumer relies on.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The mapped bookings OpenAPI contract slice.</returns>
    public static async Task<BookingsOpenApiContractDto> GetContract(CancellationToken ct)
        => await GetContract(GetCanonicalDocumentPath(), ct);

    /// <summary>
    /// Retrieves the subset of the build-time generated bookings OpenAPI contract used for
    /// generated-vs-canonical compatibility validation.
    /// </summary>
    /// <param name="ct">The cancellation token for the file read.</param>
    /// <returns>The mapped bookings OpenAPI contract slice from the generated artifact.</returns>
    public static async Task<BookingsOpenApiContractDto> GetGeneratedContract(CancellationToken ct)
        => await GetContract(GetGeneratedDocumentPath(), ct);

    private static async Task<BookingsOpenApiContractDto> GetContract(string documentPath, CancellationToken ct)
    {
        var document = await ReadDocument(documentPath, ct);

        if (document?.Info is null || document.Paths is null)
        {
            throw new InvalidOperationException("The bookings OpenAPI document is incomplete.");
        }

        if (!document.Paths.TryGetValue(RoutePrefix, out var bookingsPath) ||
            bookingsPath.Get is not null ||
            bookingsPath.Post is null)
        {
            throw new InvalidOperationException("The bookings collection path must define POST without the superseded GET operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/page", out var bookingPagePath) ||
            bookingPagePath.Get is null)
        {
            throw new InvalidOperationException("The bounded booking page path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}", out var bookingByIdPath) ||
            bookingByIdPath.Get is null ||
            bookingByIdPath.Delete is null)
        {
            throw new InvalidOperationException("The bookings item path is missing required operations.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/discount", out var discountPath) ||
            discountPath.Put is null)
        {
            throw new InvalidOperationException("The booking discount path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/details", out var detailsPath) ||
            detailsPath.Put is null)
        {
            throw new InvalidOperationException("The booking details path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/notes", out var notesPath) ||
            notesPath.Patch is null)
        {
            throw new InvalidOperationException("The booking notes path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/confirm", out var confirmPath) ||
            confirmPath.Post is null)
        {
            throw new InvalidOperationException("The booking confirm path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/cancel", out var cancelPath) ||
            cancelPath.Post is null)
        {
            throw new InvalidOperationException("The booking cancel path is missing the required operation.");
        }

        if (!document.Paths.TryGetValue($"{RoutePrefix}/{{id}}/complete", out var completePath) ||
            completePath.Post is null)
        {
            throw new InvalidOperationException("The booking complete path is missing the required operation.");
        }

        if (document.Paths.ContainsKey($"{RoutePrefix}/tour/{{tourId}}") ||
            document.Paths.ContainsKey($"{RoutePrefix}/customer/{{customerId}}"))
        {
            throw new InvalidOperationException("The superseded booking history paths must be absent.");
        }

        var createBookingSchemaReference = bookingsPath.Post.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;
        var updateBookingDiscountSchemaReference = discountPath.Put.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;
        var updateBookingDetailsSchemaReference = detailsPath.Put.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;
        var updateBookingNotesSchemaReference = notesPath.Patch.RequestBody?.Content?.ApplicationJson?.Schema?.Reference;

        if (string.IsNullOrWhiteSpace(createBookingSchemaReference) ||
            string.IsNullOrWhiteSpace(updateBookingDiscountSchemaReference) ||
            string.IsNullOrWhiteSpace(updateBookingDetailsSchemaReference) ||
            string.IsNullOrWhiteSpace(updateBookingNotesSchemaReference))
        {
            throw new InvalidOperationException("The bookings contract is missing request schema references.");
        }

        return new BookingsOpenApiContractDto(
            document.OpenApi,
            document.Info.Title,
            bookingPagePath.Get.OperationId,
            bookingByIdPath.Get.OperationId,
            bookingsPath.Post.OperationId,
            createBookingSchemaReference,
            bookingByIdPath.Delete.OperationId,
            GetRequiredReadOperationId(document.Paths, $"{RoutePrefix}/tour/{{tourId}}/page"),
            GetRequiredReadOperationId(document.Paths, $"{RoutePrefix}/customer/{{customerId}}/page"),
            discountPath.Put.OperationId,
            updateBookingDiscountSchemaReference,
            detailsPath.Put.OperationId,
            updateBookingDetailsSchemaReference,
            notesPath.Patch.OperationId,
            updateBookingNotesSchemaReference,
            confirmPath.Post.OperationId,
            cancelPath.Post.OperationId,
            completePath.Post.OperationId);
    }

    private static string GetRequiredReadOperationId(IReadOnlyDictionary<string, BookingsOpenApiPathDto> paths, string route) =>
        paths.TryGetValue(route, out var path) && path.Get is not null
            ? path.Get.OperationId
            : throw new InvalidOperationException($"The bookings path '{route}' is missing the required GET operation.");

    private static async Task<BookingsOpenApiDocumentDto?> ReadDocument(string documentPath, CancellationToken ct)
    {
        await using var stream = File.OpenRead(documentPath);
        return await JsonSerializer.DeserializeAsync<BookingsOpenApiDocumentDto>(stream, SerializerOptions, ct);
    }

    private static string GetCanonicalDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", "bookings.openapi.json");

    private static string GetGeneratedDocumentPath()
        => Path.Combine(ContractTestRepository.RootPath, "src", "ViajantesTurismo.Admin.Contracts.Http", "OpenApi", ".generated", "ViajantesTurismo.Admin.Api_bookings.json");
}
