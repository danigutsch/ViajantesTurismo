using ViajantesTurismo.Branding.AspNetCore;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Branding;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.SecurityCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class BrandingApiSecurityBaselineTests
{
    [Fact]
    public async Task Public_branding_reads_return_too_many_requests_after_policy_limit()
    {
        // Arrange
        await using var factory = BrandingApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        for (var requestNumber = 0; requestNumber < BrandingSecurityBaseline.PublicReadPermitLimit; requestNumber++)
        {
            using var allowedResponse = await client.GetAsync(new Uri("/api/v1/public/branding", UriKind.Relative), TestContext.Current.CancellationToken);
            allowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var limitedResponse = await client.GetAsync(new Uri("/api/v1/public/branding", UriKind.Relative), TestContext.Current.CancellationToken);

        // Assert
        limitedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Branding_management_mutations_return_too_many_requests_after_policy_limit()
    {
        // Arrange
        await using var factory = BrandingApiTestHost.Create(TestBrandingSettingsStore.Seeded());
        using var client = factory.CreateClient();
        var request = new BrandingSettingsDto
        {
            BrandName = "Camino Riders",
            PrimaryColor = "#112233",
            AccentColor = "#445566",
            BackgroundColor = "#FFFFFF",
            TextColor = "#000000",
            HeadingFontFamily = "Inter",
            BodyFontFamily = "Verdana",
            LogoUri = null
        };

        // Act
        for (var requestNumber = 0; requestNumber < 20; requestNumber++)
        {
            using var allowedResponse = await BrandingManagementRequests.PutSettings(client, request, "*");
            allowedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var limitedResponse = await BrandingManagementRequests.PutSettings(client, request, "*");

        // Assert
        limitedResponse.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
