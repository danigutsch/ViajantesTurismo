using SharedKernel.MalwareScanning;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Upload scanner during which the request is cancelled.</summary>
/// <param name="cancellation">The request cancellation to trigger when the scan starts.</param>
internal sealed class CancelingMediaUploadScanner(CancellationTokenSource cancellation) : IMalwareScanner
{
    /// <summary>Cancels the request and reports the cancellation.</summary>
    public async ValueTask<MalwareScanResult> Scan(Stream content, long length, CancellationToken ct)
    {
        await cancellation.CancelAsync();

        throw new OperationCanceledException(ct);
    }
}
