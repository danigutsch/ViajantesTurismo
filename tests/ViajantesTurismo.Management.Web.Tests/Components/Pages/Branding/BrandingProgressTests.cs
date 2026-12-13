using SharedKernel.Testing;
using ViajantesTurismo.Branding.Contracts.Http;
using BrandingPage = ViajantesTurismo.Management.Web.Components.Pages.Branding.Branding;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Branding;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class BrandingProgressTests : BunitContext
{
    private const string GeneratedLogoUri = "/api/v1/public/branding/logo/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private readonly FakeBrandingManagementClient brandingApi = new();
    private readonly TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public BrandingProgressTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<IBrandingManagementClient>(brandingApi);
    }

    [Fact]
    public void The_page_says_it_is_loading_until_the_settings_arrive()
    {
        // Arrange
        brandingApi.LoadGate = gate.Task;

        // Act
        var cut = Render<BrandingPage>();
        var whileLoading = cut.Markup;
        var formsWhileLoading = cut.FindAll("form").Count;
        gate.SetResult();

        // Assert
        whileLoading.ShouldContain("Loading...", StringComparison.Ordinal);
        formsWhileLoading.ShouldBe(0);
        cut.WaitForAssertion(() => cut.Find("#branding-primary-color").GetAttribute("value").ShouldBe("#0F766E"));
        cut.Markup.ShouldNotContain("Loading...", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_logo_status_announces_an_upload_in_progress_and_blocks_a_second_one()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var cut = Render<BrandingPage>();
        cut.WaitForAssertion(() => cut.Find("#branding-primary-color").GetAttribute("value").ShouldBe("#0F766E"));
        brandingApi.LogoGate = gate.Task;

        // Act
        var uploading = Task.Run(() => cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "logo.png", contentType: "image/png")), ct);
        cut.WaitForAssertion(() => cut.Find("#branding-logo-status").TextContent.ShouldBe("Uploading logo..."));
        var inputDisabled = cut.Find("#branding-logo-file").HasAttribute("disabled");
        gate.SetResult();
        await uploading;

        // Assert
        inputDisabled.ShouldBeTrue();
        cut.WaitForAssertion(() => cut.Find("#branding-logo-status").TextContent.ShouldBe("A logo is set."));
        cut.Find("#branding-logo-file").HasAttribute("disabled").ShouldBeFalse();
        cut.Find("[role=status].alert-success").TextContent.ShouldBe("Logo uploaded.");
    }

    [Fact]
    public async Task Leaving_the_page_during_an_upload_abandons_it_without_reading_the_settings_again()
    {
        // Arrange
        var ct = Xunit.TestContext.Current.CancellationToken;
        var cut = Render<BrandingPage>();
        cut.WaitForAssertion(() => cut.Find("#branding-primary-color").GetAttribute("value").ShouldBe("#0F766E"));
        brandingApi.LogoGate = gate.Task;
        var uploading = Task.Run(() => cut.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromBinary([1, 2, 3], "logo.png", contentType: "image/png")), ct);
        cut.WaitForAssertion(() => brandingApi.UploadedEntityTag.ShouldNotBeNull());
        var readsBefore = brandingApi.GetCount;

        // Act
        cut.Instance.Dispose();
        await uploading;

        // Assert
        cut.WaitForAssertion(() => cut.Find("#branding-logo-status").TextContent.ShouldBe("No logo is set."));
        brandingApi.GetCount.ShouldBe(readsBefore);
        cut.FindAll("#branding-logo-error").ShouldBeEmpty();
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public void Leaving_the_page_during_a_logo_removal_abandons_it_and_keeps_the_logo()
    {
        // Arrange
        brandingApi.Branding.LogoUri = GeneratedLogoUri;
        var cut = Render<BrandingPage>();
        cut.WaitForAssertion(() => cut.FindAll("button:contains('Remove logo')").Count.ShouldBe(1));
        brandingApi.LogoGate = gate.Task;
        var removing = cut.Find("button:contains('Remove logo')").ClickAsync();
        cut.WaitForAssertion(() => cut.Find("#branding-logo-status").TextContent.ShouldBe("Uploading logo..."));
        var removeDisabled = cut.Find("button:contains('Remove logo')").HasAttribute("disabled");

        // Act
        cut.Instance.Dispose();

        // Assert
        removeDisabled.ShouldBeTrue();
        cut.WaitForAssertion(() => cut.Find("#branding-logo-status").TextContent.ShouldBe("A logo is set."));
        removing.IsFaulted.ShouldBeFalse();
        brandingApi.RemovedEntityTag.ShouldBeNull();
        brandingApi.Branding.LogoUri.ShouldBe(GeneratedLogoUri);
        cut.FindAll(".alert-success").ShouldBeEmpty();
    }

    [Fact]
    public void The_save_button_is_unavailable_while_a_save_is_in_flight()
    {
        // Arrange
        var cut = Render<BrandingPage>();
        cut.WaitForAssertion(() => cut.Find("#branding-primary-color").GetAttribute("value").ShouldBe("#0F766E"));
        brandingApi.SaveGate = gate.Task;

        // Act
        var saving = cut.Find("form").SubmitAsync();
        var label = cut.Find("button[type=submit]").TextContent;
        var disabled = cut.Find("button[type=submit]").HasAttribute("disabled");
        var logoInputDisabled = cut.Find("#branding-logo-file").HasAttribute("disabled");
        gate.SetResult();

        // Assert
        label.ShouldBe("Saving...");
        disabled.ShouldBeTrue();
        logoInputDisabled.ShouldBeTrue();
        cut.WaitForAssertion(() => cut.Find("button[type=submit]").TextContent.ShouldBe("Save branding"));
        saving.IsFaulted.ShouldBeFalse();
        cut.Find("[role=status].alert-success").TextContent.ShouldBe("Branding saved.");
    }
}
