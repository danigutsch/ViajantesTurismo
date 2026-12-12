using System.Text.Json;
using SharedKernel.Testing;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(TestTraitNames.CategoryName, TestTraits.DocumentationCategory)]
public sealed class GeneratedEndpointRouteMapTests
{
    [Theory]
    [InlineData("Admin", "v1")]
    [InlineData("Catalog", "v1")]
    [InlineData("Catalog", "catalog")]
    [InlineData("Catalog", "public-catalog")]
    [InlineData("Branding", "branding")]
    [InlineData("Branding", "public-branding")]
    public void Published_API_operations_have_unique_operation_names(string context, string document)
    {
        // Arrange
        var source = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "src", $"ViajantesTurismo.{context}.Contracts.Http", "OpenApi", $"{document}.openapi.json");
        using var artifact = JsonDocument.Parse(File.ReadAllText(source));

        // Act
        var operations = artifact.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(method => (Route: $"{method.Name} {path.Name}", Operation: method.Value)))
            .Where(item => item.Operation.ValueKind == JsonValueKind.Object && item.Operation.TryGetProperty("responses", out _))
            .ToArray();
        var unnamedRoutes = operations.Where(item => !item.Operation.TryGetProperty("operationId", out var id)
            || string.IsNullOrWhiteSpace(id.GetString())).Select(item => item.Route).ToArray();

        // Assert
        operations.ShouldNotBeEmpty();
        unnamedRoutes.ShouldBeEmpty();
        var names = operations.Select(item => item.Operation.GetProperty("operationId").GetString()).ToArray();
        names.Distinct(StringComparer.Ordinal).Count().ShouldBe(operations.Length);
    }

    [Theory]
    [InlineData("GET", "/api/v1/bookings/{bookingId:guid}/finances", "GetBookingFinancialPage", "management API", "required")]
    [InlineData("GET", "/api/v1/payment-accounts/page", "ListPaymentAccountPage", "management API", "required")]
    [InlineData("GET", "/api/v1/documents/bookings/{bookingId:guid}/payment-instructions/page", "ListBookingPaymentInstructionPage", "management API", "required")]
    [InlineData("POST", "/api/v1/documents/{id:guid}/holds", "PlaceDocumentHold", "management API", "required")]
    [InlineData("GET", "/api/v1/public/catalog/tours/browse/page", "GetPublishedTourPage", "public API", "anonymous")]
    [InlineData("GET", "/api/v1/bookings/page", "GetBookingPage", "management API", "required")]
    [InlineData("GET", "/api/v1/bookings/tour/{tourId:guid}/page", "GetTourBookingPage", "management API", "required")]
    [InlineData("GET", "/api/v1/bookings/customer/{customerId:guid}/page", "GetCustomerBookingPage", "management API", "required")]
    [InlineData("GET", "/api/v1/customers/page", "GetCustomerPage", "management API", "required")]
    [InlineData("GET", "/api/v1/tours/page", "GetTourPage", "management API", "required")]
    [InlineData("GET", "/api/v1/catalog/tours/page", "GetTourPage", "management API", "required")]
    [InlineData("GET", "/documents/{id:guid}/download", "Download", "management web", "required")]
    public void The_route_map_preserves_full_paths_audiences_and_declared_authorization(
        string method, string path, string operation, string audience, string authorization)
    {
        // Arrange
        var document = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "docs", "architecture", "generated-endpoint-route-map.md");
        var expected = $"| `{method}` | `{path}` | {operation} | {audience} | {authorization} |";

        // Act
        var artifact = File.ReadAllText(document);

        // Assert
        artifact.ShouldContain(expected, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/api/v1/bookings")]
    [InlineData("/api/v1/bookings/tour/{tourId:guid}")]
    [InlineData("/api/v1/bookings/customer/{customerId:guid}")]
    [InlineData("/api/v1/customers")]
    [InlineData("/api/v1/tours")]
    [InlineData("/api/v1/catalog/tours")]
    [InlineData("/api/v1/public/catalog/tours")]
    [InlineData("/api/v1/public/catalog/tours/{slug}/photo-page")]
    public void The_route_map_omits_replaced_collection_reads_and_the_photo_page_alias(string path)
    {
        // Arrange
        var document = Path.Combine(RepositoryRoot.Locate("ViajantesTurismo.slnx"), "docs", "architecture", "generated-endpoint-route-map.md");
        var retiredRoute = $"| `GET` | `{path}` |";

        // Act
        var artifact = File.ReadAllText(document);

        // Assert
        artifact.ShouldNotContain(retiredRoute, StringComparison.Ordinal);
    }
}
