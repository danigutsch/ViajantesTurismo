using SharedKernel.Testing;
using SharedKernel.Testing.Web;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests;

[Trait(TestTraitNames.CategoryName, TestTraitValues.SecurityCategory)]
[TestHost(TestHost.TestServer)]
[TestScope(TestScope.Integration)]
public sealed class ManagementWebPrivacyCatalogTests
{
    [Fact]
    public async Task The_management_site_declares_its_strictly_necessary_cookies_and_asks_for_no_consent()
    {
        // Arrange
        await using var host = new ProductionManagementWebTestHost("management.example.test");

        // Act
        var declared = PrivacyCatalogSnapshot.Render(host.PrivacyCatalog).ReplaceLineEndings("\n");

        // Assert
        declared.ShouldBe(ApprovedPrivacyCatalog.Text);
    }
}
