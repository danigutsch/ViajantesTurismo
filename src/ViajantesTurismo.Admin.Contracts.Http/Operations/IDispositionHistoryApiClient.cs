using SharedKernel.HttpClients;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Contracts.Http;

/// <summary>
/// Runs the Admin-only operations of the document disposition history through the authenticated Admin API: recording
/// its completeness watermark, exporting it to a file and replaying such a file into a restored database.
/// </summary>
public interface IDispositionHistoryApiClient
{
    /// <summary>Records that the history is complete up to a settled point.</summary>
    /// <param name="completeThrough">The instant up to which the history is complete; it is sent in UTC.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The recorded watermark, or the Admin API refusal.</returns>
    Task<HttpOutcome<GetDocumentDispositionWatermarkDto>> RecordWatermark(DateTimeOffset completeThrough, CancellationToken ct);

    /// <summary>
    /// Exports the history up to its latest watermark. The file is handed over as the response stream and is not buffered;
    /// the caller disposes it.
    /// </summary>
    /// <param name="since">The earliest occurrence instant to include, or <see langword="null" /> for the whole history.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The export file, or the Admin API refusal.</returns>
    Task<HttpOutcome<DispositionHistoryExportFile>> Export(DateTimeOffset? since, CancellationToken ct);

    /// <summary>
    /// Replays an export file into the restored database. The file is streamed to the Admin API, which bounds, scans and
    /// verifies it; this client reads it once, does not buffer it and disposes it with the request.
    /// </summary>
    /// <param name="backupPoint">The recovery point of the restored backup; it is sent in UTC.</param>
    /// <param name="file">The export file content.</param>
    /// <param name="ct">Cancels the caller's request.</param>
    /// <returns>The replay summary, or the Admin API refusal.</returns>
    Task<HttpOutcome<GetDocumentDispositionReplayDto>> Replay(DateTimeOffset backupPoint, Stream file, CancellationToken ct);
}
