using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[Trait(TestTraitNames.AreaName, TestAreas.ManagementWeb)]
[TestScope(TestScope.Component)]
public sealed class UploadImageSelectionGuardTests : BunitContext
{
    [Fact]
    public async Task Files_selected_while_an_upload_is_running_do_not_replace_the_queue()
    {
        // Arrange
        var catalogApi = new FakeCatalogToursApiClient();
        Services.AddUiFailureReporting();
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
        var upload = HeldUpload.On(catalogApi);
        var cut = this.OpenUploadPage();
        var picker = cut.FindComponent<InputFile>().Instance;
        await cut.InvokeAsync(() => picker.OnChange.InvokeAsync(new InputFileChangeEventArgs([TestBrowserFiles.TourImage()])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        var uploadTask = await upload.Submit(cut);
        var statusesBefore = cut.FindAll("[data-upload-status]").Select(status => status.TextContent).ToArray();

        // Act
        await cut.InvokeAsync(() => picker.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));
        var statusesAfter = cut.FindAll("[data-upload-status]").Select(status => status.TextContent).ToArray();
        upload.Reply.TrySetResult(new CatalogMediaImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = "Cyclists on a mountain pass.",
            ResponsiveVariants = []
        });
        await uploadTask;

        // Assert
        statusesBefore.ShouldHaveSingleItem().ShouldContain("tour-image.jpg", StringComparison.Ordinal);
        statusesAfter.ShouldBe(statusesBefore);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Image uploaded and awaiting processing.", StringComparison.Ordinal));
    }
}
