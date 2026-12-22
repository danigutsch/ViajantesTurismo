namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>An image upload that reaches the API and stays in flight until the test answers it.</summary>
internal sealed class HeldUpload
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HeldUpload()
    {
    }

    /// <summary>Completes, faults or cancels the request.</summary>
    public TaskCompletionSource<CatalogMediaImageDto?> Reply
    {
        get;
    } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>The cancellation token the page passed with the request.</summary>
    public CancellationToken RequestToken
    {
        get;
        private set;
    }

    /// <summary>Makes every upload sent to <paramref name="api" /> wait for this reply.</summary>
    public static HeldUpload On(FakeCatalogToursApiClient api)
    {
        var held = new HeldUpload();
        api.UploadTourImageHandler = (_, _, _, ct) => held.Receive(ct);
        return held;
    }

    /// <summary>Records that the request arrived and returns the pending reply.</summary>
    public Task<CatalogMediaImageDto?> Receive(CancellationToken ct)
    {
        RequestToken = ct;
        _started.TrySetResult();
        return Reply.Task;
    }

    /// <summary>Submits the upload form and waits until the request is in flight; the returned task is the submission.</summary>
    public async Task<Task> Submit(IRenderedComponent<Web.Components.Pages.Catalog.UploadImage> page)
    {
        var submission = page.Find("form").SubmitAsync();
        await _started.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);
        return submission;
    }
}
