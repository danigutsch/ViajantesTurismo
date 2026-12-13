using ViajantesTurismo.Admin.Application.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

public sealed class RasterDataLogoMissingLogoTests
{
    [Fact]
    public void Missing_branding_logo_yields_no_document_logo()
    {
        // Arrange
        Uri? missing = null;

        // Act
        var logo = RasterDataLogo.From(missing);

        // Assert
        logo.ShouldBeNull();
    }
}
