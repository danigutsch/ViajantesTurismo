using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Records audited Gallery operations reads in memory.</summary>
internal sealed class TestGalleryOperationsAccessAudit : IGalleryOperationsAccessAudit
{
    private readonly List<GalleryOperationsAccessRecord> _records = [];

    /// <summary>Gets the recorded reads in order.</summary>
    public IReadOnlyList<GalleryOperationsAccessRecord> Records
    {
        get
        {
            lock (_records)
            {
                return [.. _records];
            }
        }
    }

    /// <inheritdoc />
    public ValueTask Record(GalleryOperationsAccessRecord record, CancellationToken ct)
    {
        lock (_records)
        {
            _records.Add(record);
        }

        return ValueTask.CompletedTask;
    }
}
