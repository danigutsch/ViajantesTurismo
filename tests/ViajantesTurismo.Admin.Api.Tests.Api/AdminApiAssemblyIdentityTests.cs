namespace ViajantesTurismo.Admin.Api.Tests.Api;

/// <summary>Covers how the Admin API names its assembly and its OpenAPI documents.</summary>
public sealed class AdminApiAssemblyIdentityTests
{
    [Fact]
    public void The_marker_names_the_assembly_that_declares_the_API()
    {
        // Act
        var marked = ApiMarker.Assembly;

        // Assert
        marked.ShouldBe(typeof(AdminRouteGroupExtensions).Assembly);
        marked.GetName().Name.ShouldBe("ViajantesTurismo.Admin.Api");
    }

    [Fact]
    public void The_API_publishes_one_document_per_boundary_and_one_for_the_current_version()
    {
        // Act
        var names = AdminRouteGroupExtensions.OpenApiDocumentNames;

        // Assert
        var currentVersion = AdminRouteGroupExtensions.ApiVersions.ShouldHaveSingleItem();
        names.ShouldBe(["payment-accounts", "tours", "customers", "bookings", "documents", currentVersion.OpenApiDocumentName]);
    }
}
