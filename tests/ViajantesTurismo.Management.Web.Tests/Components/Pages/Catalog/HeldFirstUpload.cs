namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Catalog;

/// <summary>An upload API that leaves the first request in flight and accepts every later one.</summary>
internal sealed class HeldFirstUpload
{
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private HeldFirstUpload()
    {
    }

    /// <summary>Completes, faults or cancels the first request.</summary>
    public TaskCompletionSource<CatalogMediaImageDto?> Reply
    {
        get;
    } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Every request that arrived, in order, with the cancellation token the page passed.</summary>
    public List<(string FileName, string AltText, CancellationToken Token)> Sent { get; } = [];

    /// <summary>Completes when the first request is in flight.</summary>
    public Task Started => _started.Task.WaitAsync(Xunit.TestContext.Current.CancellationToken);

    /// <summary>Makes <paramref name="api" /> hold its first upload.</summary>
    public static HeldFirstUpload On(FakeCatalogToursApiClient api)
    {
        var held = new HeldFirstUpload();
        api.UploadTourImageHandler = (_, request, _, ct) =>
        {
            held.Sent.Add((request.FileName, request.AltText, ct));
            if (held.Sent.Count == 1)
            {
                held._started.TrySetResult();
                return held.Reply.Task;
            }

            return Task.FromResult<CatalogMediaImageDto?>(UploadReplies.Accepted(request.AltText));
        };
        return held;
    }
}
