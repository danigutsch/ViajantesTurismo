using System.Collections.Concurrent;
using SharedKernel.MalwareScanning;

namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Media;

/// <summary>Records whether the original test photo reaches the scanner unchanged.</summary>
internal sealed class ExactGalleryUploadScanner(ReadOnlyMemory<byte> expected, Task? release = null) : IMalwareScanner
{
    private readonly TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly ConcurrentQueue<ScannedUpload> uploads = new();

    /// <summary>Signals when the upload reaches its scan.</summary>
    public Task Started => started.Task;

    /// <summary>Gets the length of the photo that every scan must receive.</summary>
    public int ExpectedLength => expected.Length;

    /// <summary>Gets what each scan saw when it began.</summary>
    public IReadOnlyCollection<ScannedUpload> Uploads => uploads;

    /// <summary>Gets the number of completed scans.</summary>
    public int Scans
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public async ValueTask<MalwareScanResult> Scan(Stream content, long length, CancellationToken ct)
    {
        var position = content.Position;
        var received = new byte[expected.Length];
        await content.ReadExactlyAsync(received, ct);
        uploads.Enqueue(new ScannedUpload(position, length, received.AsSpan().SequenceEqual(expected.Span)));
        started.TrySetResult();
        if (release is not null)
        {
            await release.WaitAsync(ct);
        }

        Scans++;
        return MalwareScanResult.Passed;
    }
}
