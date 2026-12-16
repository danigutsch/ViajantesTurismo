using SharedKernel.MalwareScanning;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Verifies the original test photo still reaches the scanner unchanged.</summary>
internal sealed class ExactGalleryUploadScanner(ReadOnlyMemory<byte> expected, Task? release = null) : IMalwareScanner
{
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Signals when the upload reaches its scan.</summary>
    public Task Started => started.Task;

    /// <summary>Gets the number of completed scans.</summary>
    public int Scans
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public async ValueTask<MalwareScanResult> Scan(Stream content, long length, CancellationToken ct)
    {
        content.Position.ShouldBe(0);
        length.ShouldBe(expected.Length);
        var received = new byte[expected.Length];
        await content.ReadExactlyAsync(received, ct);
        received.AsSpan().SequenceEqual(expected.Span).ShouldBeTrue();
        started.TrySetResult();
        if (release is not null)
        {
            await release.WaitAsync(ct);
        }

        Scans++;
        return MalwareScanResult.Passed;
    }
}
