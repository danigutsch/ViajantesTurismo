namespace ViajantesTurismo.Catalog.Api.Tests.Api.Branding;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
[SharedKernel.Testing.TestHost(SharedKernel.Testing.TestHost.TestServer)]
public sealed class BrandingApiEndpointTests
{
    private const string PublicSettingsPath = $"/api/v1/{BrandingRoutes.PublicSettingsPath}";

    [Fact]
    public async Task Public_branding_endpoint_returns_defaults_when_no_settings_are_saved()
    {
        // Arrange
        await using var factory = BrandingApiTestHost.Create();
        using var client = factory.CreateClient();

        // Act
        using var response = await client.GetAsync(new Uri(PublicSettingsPath, UriKind.Relative), TestContext.Current.CancellationToken);
        var settings = await response.Content.ReadFromJsonAsync<BrandingSettingsDto>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var cacheControl = response.Headers.CacheControl.ShouldNotBeNull();
        cacheControl.Public.ShouldBeTrue();
        settings.ShouldNotBeNull();
        settings.BrandName.ShouldBe("Viajantes Turismo");
        settings.PrimaryColor.ShouldBe("#0F766E");
        settings.AccentColor.ShouldBe("#C2410C");
        settings.BackgroundColor.ShouldBe("#FFFBF5");
        settings.TextColor.ShouldBe("#1F2937");
        settings.HeadingFontFamily.ShouldBe("Georgia");
        settings.BodyFontFamily.ShouldBe("system-ui");
        settings.LogoUri.ShouldBeNull();
    }

    [Fact]
    public async Task Branding_management_endpoint_refuses_colours_that_break_text_contrast()
    {
        // Arrange
        var store = TestBrandingSettingsStore.Seeded();
        await using var factory = BrandingApiTestHost.Create(store);
        using var client = factory.CreateClient();
        var request = new BrandingSettingsDto
        {
            BrandName = "Viajantes Turismo",
            PrimaryColor = "#112233",
            AccentColor = "#F97316",
            BackgroundColor = "#FFFFFF",
            TextColor = "#BBBBBB",
            HeadingFontFamily = "Georgia",
            BodyFontFamily = "Verdana"
        };

        // Act
        using var response = await BrandingManagementRequests.PutSettings(client, request, "*");
        var problem = await response.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(TestContext.Current.CancellationToken);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        problem.ShouldNotBeNull().Errors.Keys.Order(StringComparer.Ordinal).ToArray().ShouldBe(
            [nameof(BrandingSettingsDto.AccentColor), nameof(BrandingSettingsDto.PrimaryColor), nameof(BrandingSettingsDto.TextColor)]);
    }
}
