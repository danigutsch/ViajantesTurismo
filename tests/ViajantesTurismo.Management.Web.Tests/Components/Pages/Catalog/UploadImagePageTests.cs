using SharedKernel.Testing;
using SharedKernel.Blazor;
using ViajantesTurismo.Management.Web.Tests.Infrastructure;
using SharedKernel.HttpClients;
using System.Globalization;
using CatalogContractConstants = ViajantesTurismo.Catalog.Contracts.Application.ContractConstants;
using CatalogImageUploadFileReader = ViajantesTurismo.Management.Web.Components.Pages.Catalog.CatalogImageUploadFileReader;
using UploadImage = ViajantesTurismo.Management.Web.Components.Pages.Catalog.UploadImage;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

[Trait(TestTraitNames.CategoryName, TestTraits.ComponentCategory)]
[TestScope(TestScope.Component)]
public sealed class UploadImagePageTests : BunitContext
{
    private readonly FakeCatalogToursApiClient catalogApi = new();
    private readonly RecordingUiFailureReporter failures = new();

    public UploadImagePageTests()
    {
        Services.AddUiFailureReporting();
        Services.AddSingleton<IUiFailureReporter>(failures);
        Services.AddSingleton<ICatalogToursApiClient>(catalogApi);
    }

    [Fact]
    public void Displays_the_shared_catalog_upload_limit()
    {
        // Arrange
        var expectedLimitInMebibytes = CatalogContractConstants.MaxMediaUploadBytes / (1024 * 1024);

        // Act
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));

        // Assert
        cut.Markup.ShouldContain($"Maximum size: {expectedLimitInMebibytes} MiB.", StringComparison.Ordinal);
    }

    [Fact]
    public void Opens_browser_file_reads_with_the_shared_catalog_upload_limit()
    {
        // Arrange
        var file = TestBrowserFiles.TourImage();

        // Act
        using var stream = CatalogImageUploadFileReader.Open(file, Xunit.TestContext.Current.CancellationToken);

        // Assert
        file.MaximumAllowedSize.ShouldBe(CatalogContractConstants.MaxMediaUploadBytes);
    }

    [Fact]
    public async Task Uploads_selected_image_and_displays_processing_confirmation()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var file = TestBrowserFiles.TourImage();
        catalogApi.UploadedImage = new CatalogMediaImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = "Cyclists on a mountain pass.",
            ResponsiveVariants = []
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, tourId));
        var fileInput = cut.FindComponent<InputFile>();

        // Act
        await cut.InvokeAsync(() => fileInput.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        await cut.Find("#caption").ChangeAsync("Mountain pass");
        await cut.Find("form").SubmitAsync();
        await cut.WaitForStateAsync(() => cut.FindAll("[role='status']").Count == 1);

        // Assert
        catalogApi.LastUploadedTourId.ShouldBe(tourId);
        catalogApi.LastUploadedFileName.ShouldBe(file.Name);
        catalogApi.LastUploadedContentType.ShouldBe(file.ContentType);
        catalogApi.LastUploadedAltText.ShouldBe("Cyclists on a mountain pass.");
        catalogApi.LastUploadedCaption.ShouldBe("Mountain pass");
        cut.Find("[role='status']").TextContent.ShouldBe("Image uploaded and awaiting processing.");
        cut.FindAll("[role='alert']").ShouldBeEmpty();
        cut.Find("button[type='submit']").HasAttribute("disabled").ShouldBeTrue();
    }

    [Fact]
    public async Task Cancel_moves_focus_to_the_status_region_that_outlives_the_cancel_button()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        catalogApi.UploadTourImageHandler = (_, _, _, _) =>
        {
            requestStarted.TrySetResult();
            return requestCompletion.Task;
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        var uploadTask = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);

        // Act
        var cancel = cut.Find("button[aria-label='Cancel upload of tour-image.jpg']");
        await cancel.FocusAsync();
        await cancel.ClickAsync();
        requestCompletion.TrySetResult(null);
        await uploadTask;

        // Assert
        cut.Find("section[aria-label='Catalog image upload status']").GetAttribute("tabindex").ShouldBe("-1");
        JSInterop.Invocations.ShouldContain(invocation => invocation.Identifier == "Blazor._internal.domWrapper.focus");
    }

    [Fact]
    public async Task Cancel_targets_the_selected_image_and_late_completion_cannot_replace_canceled_state()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        catalogApi.UploadTourImageHandler = (_, _, _, _) =>
        {
            requestStarted.TrySetResult();
            return requestCompletion.Task;
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        var uploadTask = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        var cancelButton = cut.Find("button[aria-label='Cancel upload of tour-image.jpg']");
        cancelButton.TagName.ShouldBe("BUTTON");
        cancelButton.GetAttribute("type").ShouldBe("button");
        await cancelButton.ClickAsync();
        requestCompletion.TrySetResult(new CatalogMediaImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = "Cyclists on a mountain pass.",
            ResponsiveVariants = []
        });
        await uploadTask;

        // Assert
        catalogApi.LastUploadCancellationToken.IsCancellationRequested.ShouldBeTrue();
        cut.Find("[data-upload-status]").TextContent.ShouldContain("Canceled", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Image uploaded and awaiting processing.", StringComparison.Ordinal);
        cut.Find("#altText").GetAttribute("value").ShouldBe("Cyclists on a mountain pass.");
    }

    [Fact]
    public async Task Empty_image_is_rejected_without_starting_an_upload()
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage([]);
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldContain("non-empty image file", StringComparison.Ordinal);
        catalogApi.UploadTourImageCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Canceled_upload_failure_cannot_replace_a_successful_retry()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRequestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;
        catalogApi.UploadTourImageHandler = (_, request, progress, _) =>
        {
            if (Interlocked.Increment(ref callCount) == 1)
            {
                requestStarted.TrySetResult();
                return oldRequestCompletion.Task;
            }

            progress?.Report(request.ContentLength);
            return Task.FromResult<CatalogMediaImageDto?>(new CatalogMediaImageDto
            {
                Id = Guid.CreateVersion7(),
                AltText = request.AltText,
                ResponsiveVariants = []
            });
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        var oldUpload = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        await cut.Find("button[aria-label='Cancel upload of tour-image.jpg']").ClickAsync();
        await cut.Find("form").SubmitAsync();
        oldRequestCompletion.TrySetException(new HttpRequestException("Late failure."));
        await oldUpload;

        // Assert
        callCount.ShouldBe(2);
        cut.Find("[role='status']").TextContent.ShouldContain("Image uploaded and awaiting processing", StringComparison.Ordinal);
        cut.FindAll("[role='alert']").ShouldBeEmpty();
    }

    [Fact]
    public async Task Displays_authoritative_transport_bytes_then_indeterminate_server_phases_with_polite_announcements()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        IProgress<long>? reportedProgress = null;
        catalogApi.UploadTourImageHandler = (_, _, progress, _) =>
        {
            reportedProgress = progress;
            requestStarted.TrySetResult();
            return requestCompletion.Task;
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage(new byte[100]);
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        var uploadTask = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        var progress = reportedProgress.ShouldNotBeNull();
        progress.Report(25);

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find("progress[value]").GetAttribute("value").ShouldBe(25L.ToString(CultureInfo.InvariantCulture)));
        cut.Find("progress[value]").GetAttribute("max").ShouldBe(file.Size.ToString(CultureInfo.InvariantCulture));
        cut.Find("[role='status'].visually-hidden").ShouldNotBeNull();

        // Act
        progress.Report(file.Size);

        // Assert
        await cut.WaitForAssertionAsync(() => cut.Find("progress:not([value])").ShouldNotBeNull());
        cut.Find("[data-upload-status]").TextContent.ShouldContain("scanning, validating, decoding", StringComparison.Ordinal);
        cut.Find("[data-upload-status]").TextContent.ShouldContain("Progress is indeterminate", StringComparison.Ordinal);

        requestCompletion.TrySetResult(new CatalogMediaImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = "Cyclists on a mountain pass.",
            ResponsiveVariants = []
        });
        await uploadTask;
    }

    [Fact]
    public async Task Retry_preserves_form_values_and_uses_a_new_cancellation_token()
    {
        // Arrange
        var callCount = 0;
        var firstToken = CancellationToken.None;
        var retryToken = CancellationToken.None;
        catalogApi.UploadTourImageHandler = (_, request, progress, ct) =>
        {
            if (Interlocked.Increment(ref callCount) == 1)
            {
                firstToken = ct;
                throw new HttpRequestException("Catalog unavailable.");
            }

            retryToken = ct;
            progress?.Report(request.ContentLength);
            return Task.FromResult<CatalogMediaImageDto?>(new CatalogMediaImageDto
            {
                Id = Guid.CreateVersion7(),
                AltText = request.AltText,
                ResponsiveVariants = []
            });
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        await cut.Find("#caption").ChangeAsync("Mountain pass");

        // Act
        await cut.Find("form").SubmitAsync();
        cut.Find("button[type='submit']").TextContent.ShouldContain("Retry upload", StringComparison.Ordinal);
        await cut.Find("form").SubmitAsync();

        // Assert
        callCount.ShouldBe(2);
        firstToken.CanBeCanceled.ShouldBeTrue();
        retryToken.CanBeCanceled.ShouldBeTrue();
        retryToken.ShouldNotBe(firstToken);
        cut.Find("#altText").GetAttribute("value").ShouldBe("Cyclists on a mountain pass.");
        cut.Find("#caption").GetAttribute("value").ShouldBe("Mountain pass");
        cut.Find("[role='status']").TextContent.ShouldContain("Image uploaded and awaiting processing", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Many_byte_progress_updates_produce_only_a_few_polite_announcements()
    {
        // Arrange
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requestCompletion = new TaskCompletionSource<CatalogMediaImageDto?>(TaskCreationOptions.RunContinuationsAsynchronously);
        IProgress<long>? reportedProgress = null;
        catalogApi.UploadTourImageHandler = (_, _, progress, _) =>
        {
            reportedProgress = progress;
            requestStarted.TrySetResult();
            return requestCompletion.Task;
        };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage(new byte[200]);
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");
        var announcements = new HashSet<string>(StringComparer.Ordinal);

        // Act
        var uploadTask = cut.Find("form").SubmitAsync();
        await requestStarted.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        var progress = reportedProgress.ShouldNotBeNull();
        for (var transferred = 1L; transferred < file.Size; transferred++)
        {
            progress.Report(transferred);
            var expected = transferred.ToString(CultureInfo.InvariantCulture);
            await cut.WaitForAssertionAsync(() => cut.Find("progress[value]").GetAttribute("value").ShouldBe(expected));
            announcements.Add(cut.Find("[role='status'].visually-hidden").TextContent);
        }

        // Assert
        announcements.Count.ShouldBeLessThanOrEqualTo(10);

        requestCompletion.TrySetResult(new CatalogMediaImageDto
        {
            Id = Guid.CreateVersion7(),
            AltText = "Cyclists on a mountain pass.",
            ResponsiveVariants = []
        });
        await uploadTask;
    }

    [Fact]
    public async Task An_upload_that_met_another_gallery_change_keeps_the_form_for_a_retry()
    {
        // Arrange
        catalogApi.ImageChangedMeanwhile = true;
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("The tour or its gallery changed during the upload, and the image was not saved. Upload it again.");
        cut.Find("#altText").GetAttribute("value").ShouldBe("Cyclists on a mountain pass.");
        cut.Find("button[type='submit']").TextContent.ShouldContain("Retry upload", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validation_problem_text_from_the_server_is_not_rendered_in_the_alert_or_live_region()
    {
        // Arrange
        const string Hostile = "<script>alert(1)</script> at Server.Internal.Handler() in /src/Secret.cs:line 42";
        catalogApi.UploadValidationErrors = new Dictionary<string, string[]> { ["file"] = [Hostile, "System.NullReferenceException: Object reference"] };
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("Image could not be uploaded. Check that it is a valid image at least 320 pixels wide.");
        cut.Find("[data-upload-status]").TextContent.ShouldContain("Image could not be uploaded. Check that it is a valid image at least 320 pixels wide.", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("NullReferenceException", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Validation_exception_text_from_the_server_is_not_rendered_in_the_alert_or_live_region()
    {
        // Arrange
        const string Hostile = "<script>alert(1)</script> at Server.Internal.Handler() in /src/Secret.cs:line 42";
        catalogApi.UploadTourImageHandler = (_, _, _, _) => throw new ContractValidationException(
            "Validation failed",
            new Dictionary<string, string[]> { ["file"] = [Hostile] });
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage();
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        cut.Find("[role='alert']").TextContent.ShouldBe("Image could not be uploaded. Check that it is a valid image at least 320 pixels wide.");
        cut.Markup.ShouldNotContain("alert(1)", StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("Secret.cs", StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unreadable_image_reports_the_read_fault_and_shows_fixed_copy_without_the_exception_text()
    {
        // Arrange
        var cut = Render<UploadImage>(parameters => parameters.Add(component => component.Id, Guid.CreateVersion7()));
        var file = TestBrowserFiles.TourImage(openFailure: new IOException("disk path /srv/private/tour-image.jpg"));
        await cut.InvokeAsync(() => cut.FindComponent<InputFile>().Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
        await cut.Find("#altText").ChangeAsync("Cyclists on a mountain pass.");

        // Act
        await cut.Find("form").SubmitAsync();

        // Assert
        var expectedLimitInMebibytes = CatalogContractConstants.MaxMediaUploadBytes / (1024 * 1024);
        var expectedMessage = $"Image could not be read. Check that it is no larger than {expectedLimitInMebibytes} MiB and try again.";
        cut.Find("[role='alert']").TextContent.ShouldBe(expectedMessage);
        cut.Find("[data-upload-status]").TextContent.ShouldContain(expectedMessage, StringComparison.Ordinal);
        cut.Markup.ShouldNotContain("/srv/private", StringComparison.Ordinal);
        failures.Reports.ShouldBe([(nameof(IOException), "catalog.upload-image.read")]);
        catalogApi.UploadTourImageCallCount.ShouldBe(0);
    }
}
