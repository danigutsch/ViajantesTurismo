using SharedKernel.Blazor;
using SharedKernel.Testing;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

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
        var ct = Xunit.TestContext.Current.CancellationToken;
        var catalogApi = new FakeCatalogToursApiClient();
        Services.AddUiFailureReporting();
        Services.AddSingleton<IUiFailureReporter>(new RecordingUiFailureReporter());
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        catalogApi.UploadTourImageHandler = (_, _, _, _) =>
        {
            requestStarted.TrySetResult();
            return requestCompletion.Task;
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var picker = cut.FindComponent<InputFile>().Instance;
        await cut.InvokeAsync(() => picker.OnChange.InvokeAsync(new InputFileChangeEventArgs([TestBrowserFiles.TourImage()])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        var uploadTask = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(ct);
        var statusesBefore = cut.FindAll("[data-upload-status]").Select(status => status.TextContent).ToArray();

        // Act
        await cut.InvokeAsync(() => picker.OnChange.InvokeAsync(new InputFileChangeEventArgs([])));
        var statusesAfter = cut.FindAll("[data-upload-status]").Select(status => status.TextContent).ToArray();
        requestCompletion.TrySetResult(new CatalogMediaImageDto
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
