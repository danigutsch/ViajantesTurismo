using System.Net;
using SharedKernel.Testing;
using ViajantesTurismo.Branding.Contracts.Http;
using ViajantesTurismo.Management.Web.Helpers;
using BrandingPage = ViajantesTurismo.Management.Web.Components.Pages.Branding.Branding;

namespace ViajantesTurismo.Management.WebTests.Components.Pages.Branding;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BrandingLogoFailureTests : BunitContext
{
    private const string GeneratedLogoUri = "/api/v1/public/branding/logo/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private readonly FakeBrandingApiClient brandingApi = new();

    public BrandingLogoFailureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IBrandingManagementClient>(brandingApi);
    }

    [Fact]
    public void A_logo_is_not_uploaded_when_the_settings_never_loaded()
    {
        // Arrange
        brandingApi.ReturnEmptyGetResponse = true;
        var cut = Render<BrandingPage>();
        cut.WaitForState(() => cut.Markup.Contains("couldn't load branding", StringComparison.Ordinal), TimeSpan.FromSeconds(2));

        // Act
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "logo.png", contentType: "image/png"));

        // Assert
        cut.WaitForAssertion(() => cut.Find(".alert-danger").TextContent.ShouldBe(UserFacingErrorMessage.ForOperation("upload the logo")));
        brandingApi.UploadedContent.ShouldBeNull();
        cut.Find("#branding-logo-status").TextContent.ShouldBe("No logo is set.");
    }

    [Fact]
    public void A_logo_over_the_size_limit_is_refused_before_it_is_sent()
    {
        // Arrange
        var cut = Render<BrandingPage>();
        cut.WaitForState(() => cut.Find("#branding-primary-color").GetAttribute("value") == "#0F766E", TimeSpan.FromSeconds(2));
        var oversized = new byte[(1024 * 1024) + 1];

        // Act
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary(oversized, "logo.png", contentType: "image/png"));

        // Assert
        cut.WaitForState(() => cut.FindAll("#branding-logo-error").Count == 1, TimeSpan.FromSeconds(2));
        cut.Find("#branding-logo-error").TextContent.ShouldBe("The logo is larger than 1 MiB. Choose a smaller image.");
        brandingApi.UploadedContent.ShouldBeNull();
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "The logo scanner is unavailable. Try again later.")]
    [InlineData(HttpStatusCode.InternalServerError, "We couldn't upload the logo right now. Please try again.")]
    public void A_refused_upload_explains_whether_the_scanner_is_unavailable(HttpStatusCode status, string expected)
    {
        // Arrange
        brandingApi.UploadFailureStatus = status;
        var cut = Render<BrandingPage>();
        cut.WaitForState(() => cut.Find("#branding-primary-color").GetAttribute("value") == "#0F766E", TimeSpan.FromSeconds(2));

        // Act
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "logo.png", contentType: "image/png"));

        // Assert
        cut.WaitForState(() => cut.FindAll("#branding-logo-error").Count == 1, TimeSpan.FromSeconds(2));
        cut.Find("#branding-logo-error").TextContent.ShouldBe(expected);
        cut.Find("#branding-logo-status").TextContent.ShouldBe("No logo is set.");
    }

    [Fact]
    public void A_logo_that_cannot_be_confirmed_after_upload_is_not_reported_as_uploaded()
    {
        // Arrange
        var cut = Render<BrandingPage>();
        cut.WaitForState(() => cut.Find("#branding-primary-color").GetAttribute("value") == "#0F766E", TimeSpan.FromSeconds(2));
        brandingApi.ReturnEmptyGetResponse = true;

        // Act
        cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "logo.png", contentType: "image/png"));

        // Assert
        cut.WaitForAssertion(() => cut.Find(".alert-danger").TextContent.ShouldBe(UserFacingErrorMessage.ForOperation("update the logo")));
        brandingApi.UploadedContent.ShouldBe([1, 2, 3]);
        cut.Markup.ShouldNotContain("Logo uploaded.", StringComparison.Ordinal);
    }

    [Fact]
    public void A_refused_logo_removal_keeps_the_logo()
    {
        // Arrange
        brandingApi.Branding.LogoUri = GeneratedLogoUri;
        var cut = Render<BrandingPage>();
        cut.WaitForState(() => cut.Find("#branding-logo-status").TextContent == "A logo is set.", TimeSpan.FromSeconds(2));
        brandingApi.UploadFailureStatus = HttpStatusCode.ServiceUnavailable;

        // Act
        cut.Find("button:contains('Remove logo')").Click();

        // Assert
        cut.WaitForState(() => cut.FindAll("#branding-logo-error").Count == 1, TimeSpan.FromSeconds(2));
        cut.Find("#branding-logo-error").TextContent.ShouldBe("The logo scanner is unavailable. Try again later.");
        cut.Find("#branding-logo-status").TextContent.ShouldBe("A logo is set.");
        cut.Markup.ShouldNotContain("Logo removed.", StringComparison.Ordinal);
    }
}
