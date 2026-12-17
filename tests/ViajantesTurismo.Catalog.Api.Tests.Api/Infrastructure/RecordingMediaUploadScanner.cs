using SharedKernel.MalwareScanning;
using ViajantesTurismo.UploadWire.Testing;

namespace ViajantesTurismo.Catalog.Api.Tests.Api.Infrastructure;

/// <summary>Media upload scanner that records what it received and reports the content clean.</summary>
/// <param name="recorder">The recorder that captures each scan.</param>
internal sealed class RecordingMediaUploadScanner(ScanRecorder recorder) : IMalwareScanner
{
    /// <inheritdoc />
    public async ValueTask<MalwareScanResult> Scan(Stream content, long length, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);

        await recorder.Record(content, ct).ConfigureAwait(false);
        return MalwareScanResult.Passed;
    }
}
