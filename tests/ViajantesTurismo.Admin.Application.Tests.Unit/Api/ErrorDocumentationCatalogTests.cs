using Microsoft.AspNetCore.Builder;
using ViajantesTurismo.Admin.Api.Errors;
using ViajantesTurismo.Admin.Domain.Tours;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Api;

public sealed class ErrorDocumentationCatalogTests
{
    [Fact]
    public void Read_collects_generated_error_catalogs_from_admin_domain_and_application()
    {
        // Arrange
        var assemblies = ErrorDocumentationCatalog.Assemblies;

        // Act
        var entries = ErrorDocumentationCatalog.Read(assemblies);

        // Assert
        assemblies.ShouldBe(new[] { typeof(TourErrors).Assembly, typeof(IQueryService).Assembly });
        entries.ShouldNotBeEmpty();
        entries.Select(static entry => entry.Identifier).ShouldBe(
            entries.Select(static entry => entry.Identifier).Order(StringComparer.Ordinal));
        entries.ShouldContain(static entry =>
            string.Equals(entry.ProviderType, "ViajantesTurismo.Admin.Domain.Tours.TourErrors", StringComparison.Ordinal)
            && string.Equals(entry.MemberName, "TourNotFound", StringComparison.Ordinal)
            && string.Equals(entry.Code, "not_found", StringComparison.Ordinal));
        entries.ShouldContain(static entry =>
            string.Equals(entry.ProviderType, "ViajantesTurismo.Admin.Application.Import.CsvErrors", StringComparison.Ordinal)
            && string.Equals(entry.MemberName, "RequiredHeaderMissing", StringComparison.Ordinal)
            && string.Equals(entry.Code, "invalid", StringComparison.Ordinal));
        entries.ShouldContain(static entry =>
            string.Equals(entry.ProviderType, "ViajantesTurismo.Admin.Domain.Customers.CustomerErrors", StringComparison.Ordinal)
            && string.Equals(entry.MemberName, "EmailAlreadyExists", StringComparison.Ordinal)
            && string.Equals(entry.Status, "Conflict", StringComparison.Ordinal)
            && entry.HttpStatusCode == 409);
        entries.ShouldAllSatisfy(static entry => entry.DocumentationPath.ShouldBe("docs/errors/README.md"));
    }

    [Theory]
    [InlineData("GenderTooLong", "Gender cannot exceed 64 characters.")]
    [InlineData("AllergiesTooLong", "Allergies cannot exceed 500 characters.")]
    [InlineData("InvalidMinCustomers", "Minimum customers must be between 1 and 20. Received: {value}.")]
    public void A_documented_limit_is_a_number(string member, string expected)
    {
        // Act
        var entries = ErrorDocumentationCatalog.Read(ErrorDocumentationCatalog.Assemblies);

        // Assert
        entries.Where(entry => string.Equals(entry.MemberName, member, StringComparison.Ordinal)).ShouldHaveSingleItem().DetailTemplate.ShouldBe(expected);
    }

    [Fact]
    public void Read_rejects_catalogs_that_share_an_identifier()
    {
        // Arrange
        var domain = typeof(TourErrors).Assembly;

        // Act
        Action read = () => ErrorDocumentationCatalog.Read([domain, domain]);
        var exception = read.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldStartWith("Duplicate error catalog identifier '", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mapping_the_endpoints_fails_at_startup_when_catalogs_share_an_identifier()
    {
        // Arrange
        await using var app = WebApplication.CreateSlimBuilder().Build();
        var domain = typeof(TourErrors).Assembly;

        // Act
        Action map = () => app.MapErrorDocumentation([domain, domain]);
        var exception = map.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldStartWith("Duplicate error catalog identifier '", StringComparison.Ordinal);
    }
}
