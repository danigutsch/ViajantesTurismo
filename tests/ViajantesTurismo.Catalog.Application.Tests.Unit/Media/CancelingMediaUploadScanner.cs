using ViajantesTurismo.Catalog.Application.Media;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Media;

/// <summary>Upload scanner during which the request is cancelled.</summary>
/// <param name="cancellation">The request cancellation to trigger when the scan starts.</param>
internal sealed class CancelingMediaUploadScanner(CancellationTokenSource cancellation) : IMediaUploadScanner
{
    /// <summary>Cancels the request and reports the cancellation.</summary>
    public async ValueTask<MediaUploadScanResult> Scan(MediaUploadScanRequest request, CancellationToken ct)
    {
        await cancellation.CancelAsync();

        throw new OperationCanceledException(ct);
    }
}
