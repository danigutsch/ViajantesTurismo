namespace ViajantesTurismo.Catalog.Application.Gallery;

/// <summary>Appends the private audit for read-only Gallery operations.</summary>
public interface IGalleryOperationsAccessAudit
{
    /// <summary>Durably records one read before its metadata is returned.</summary>
    /// <param name="record">The audited read.</param>
    /// <param name="ct">Cancellation token for the write.</param>
    /// <returns>A task that completes when the audit row is saved.</returns>
    ValueTask Record(GalleryOperationsAccessRecord record, CancellationToken ct);
}
