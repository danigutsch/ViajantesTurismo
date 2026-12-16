using SharedKernel.ContentRights;
using System.Collections.Concurrent;
using SharedKernel.Results;

namespace ViajantesTurismo.Catalog.Testing.Infrastructure;

/// <summary>Keeps photo credits and their audit records in memory, saving each change with its audit record.</summary>
public sealed class TestPhotoCreditStore : IContentCreditStore
{
    private readonly ConcurrentDictionary<Guid, ContentCredit> creditsByImage = new();
    private readonly ConcurrentQueue<ContentCreditAuditRecord> audit = new();

    /// <summary>Gets every saved audit record in save order.</summary>
    public IReadOnlyList<ContentCreditAuditRecord> AuditRecords => [.. audit];

    /// <summary>Gets or sets the failure that the next save returns instead of storing the change.</summary>
    public Result? RefuseNextSaveWith
    {
        get; set;
    }

    /// <inheritdoc />
    public ValueTask<ContentCredit?> GetCredit(Guid subjectId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(creditsByImage.GetValueOrDefault(subjectId));
    }

    /// <inheritdoc />
    public ValueTask<Result> Save(ContentCredit credit, ContentCreditAuditRecord auditRecord, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credit);
        ArgumentNullException.ThrowIfNull(auditRecord);
        ct.ThrowIfCancellationRequested();

        if (RefuseNextSaveWith is { } refusal)
        {
            RefuseNextSaveWith = null;
            return ValueTask.FromResult(refusal);
        }

        if (!creditsByImage.TryAdd(credit.SubjectId, credit))
        {
            creditsByImage[credit.SubjectId] = credit;
            StoredVersion.Raise(credit);
        }

        audit.Enqueue(auditRecord);
        return ValueTask.FromResult(Result.Ok());
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyList<ContentCreditAuditRecord>> ListAudit(Guid subjectId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<ContentCreditAuditRecord> records = [.. audit.Where(record => record.SubjectId == subjectId)];
        return ValueTask.FromResult(records);
    }

    /// <inheritdoc />
    public ValueTask<IReadOnlyDictionary<Guid, ContentCredit>> ListPublished(IReadOnlyCollection<Guid> subjectIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subjectIds);
        ct.ThrowIfCancellationRequested();

        IReadOnlyDictionary<Guid, ContentCredit> published = subjectIds
            .Distinct()
            .Select(id => creditsByImage.GetValueOrDefault(id))
            .OfType<ContentCredit>()
            .Where(credit => credit.IsPublished)
            .ToDictionary(credit => credit.SubjectId);
        return ValueTask.FromResult(published);
    }
}
