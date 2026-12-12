using SharedKernel.HttpClients;

namespace ViajantesTurismo.Management.Web.Tests.Components.Pages.Operations;

/// <summary>Answers watermark and replay requests from test-supplied functions and counts each kind of request.</summary>
internal sealed class ScriptedDispositionHistoryApiClient : IDispositionHistoryApiClient
{
    /// <summary>Gets or sets the answer to a watermark request.</summary>
    public Func<CancellationToken, Task<HttpOutcome<GetDocumentDispositionWatermarkDto>>>? Watermark
    {
        get; set;
    }

    /// <summary>Gets or sets the answer to a replay request.</summary>
    public Func<CancellationToken, Task<HttpOutcome<GetDocumentDispositionReplayDto>>>? ReplayAnswer
    {
        get; set;
    }

    /// <summary>Gets the number of watermark requests received.</summary>
    public int WatermarkRequests
    {
        get; private set;
    }

    /// <summary>Gets the number of replay requests received.</summary>
    public int ReplayRequests
    {
        get; private set;
    }

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDispositionWatermarkDto>> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct)
    {
        WatermarkRequests++;
        return await (Watermark ?? throw new NotSupportedException())(ct);
    }

    /// <inheritdoc />
    public Task<HttpOutcome<DispositionHistoryExportFile>> Export(DateTimeOffset? since, CancellationToken ct) =>
        throw new NotSupportedException();

    /// <inheritdoc />
    public async Task<HttpOutcome<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, Stream file, CancellationToken ct)
    {
        ReplayRequests++;
        return await (ReplayAnswer ?? throw new NotSupportedException())(ct);
    }
}
