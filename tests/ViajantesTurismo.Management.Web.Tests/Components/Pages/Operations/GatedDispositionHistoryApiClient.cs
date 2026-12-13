using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>A disposition history client whose replay stays in flight until its caller cancels it.</summary>
internal sealed class GatedDispositionHistoryApiClient : IDispositionHistoryApiClient
{
    private readonly TaskCompletionSource<CancellationToken> _replayStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the token of the replay once the page has started one.</summary>
    public Task<CancellationToken> ReplayStarted => _replayStarted.Task;

    /// <inheritdoc />
    public Task<HttpOutcome<GetDocumentDispositionWatermarkDto>> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public Task<HttpOutcome<DispositionHistoryExportFile>> Export(DateTimeOffset? since, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, Stream file, CancellationToken ct)
    {
        _replayStarted.TrySetResult(ct);
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        throw new InvalidOperationException("The gated replay only ends by cancellation.");
    }
}
