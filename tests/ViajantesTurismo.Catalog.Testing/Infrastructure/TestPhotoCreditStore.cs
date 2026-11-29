using System.Collections.Concurrent;
using ViajantesTurismo.Catalog.Application.Media;
using ViajantesTurismo.Catalog.Domain.Media;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Keeps photo credits and their audit records in memory, saving each change with its audit record.</summary>
public sealed class TestPhotoCreditStore : IPhotoCreditStore
{
    private readonly ConcurrentDictionary<Guid, PhotoCredit> creditsByImage = new();
    private readonly ConcurrentQueue<PhotoCreditAuditRecord> audit = new();

    /// <summary>Gets every saved audit record in save order.</summary>
    public IReadOnlyList<PhotoCreditAuditRecord> AuditRecords => [.. audit];

    /// <inheritdoc />
    public ValueTask<PhotoCredit?> GetCredit(Guid imageId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(creditsByImage.GetValueOrDefault(imageId));
    }

    /// <inheritdoc />
    public ValueTask Save(PhotoCredit credit, PhotoCreditAuditRecord auditRecord, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);
        ArgumentNullException.ThrowIfNull(auditRecord);
        ct.ThrowIfCancellationRequested();

        creditsByImage[credit.ImageId] = credit;
        audit.Enqueue(auditRecord);
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<PhotoCreditAuditRecord>> ListAudit(Guid imageId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<PhotoCreditAuditRecord> records = [.. audit.Where(record => record.ImageId == imageId)];
        return ValueTask.FromResult(records);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyDictionary<Guid, PhotoCredit>> ListPublished(IReadOnlyCollection<Guid> imageIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(imageIds);
        ct.ThrowIfCancellationRequested();

        IReadOnlyDictionary<Guid, PhotoCredit> published = imageIds
            .Distinct()
            .Select(id => creditsByImage.GetValueOrDefault(id))
            .OfType<PhotoCredit>()
            .Where(credit => credit.IsPublished)
            .ToDictionary(credit => credit.ImageId);
        return ValueTask.FromResult(published);
    }
}
