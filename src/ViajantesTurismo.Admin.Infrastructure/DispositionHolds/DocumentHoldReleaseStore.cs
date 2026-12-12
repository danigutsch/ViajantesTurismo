using Microsoft.EntityFrameworkCore;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Infrastructure.DispositionHolds;

/// <summary>EF Core store of hold release requests over the Admin write context.</summary>
/// <param name="dbContext">The write context that tracks and commits requests with the hold and its audit.</param>
internal sealed class DocumentHoldReleaseStore(AdminWriteDbContext dbContext) : IDocumentHoldReleaseStore
{
    /// <inheritdoc />
    public async Task<DocumentHoldReleaseRequest?> FindPending(Guid holdId, CancellationToken ct) =>
        await dbContext.DocumentHoldReleaseRequests.SingleOrDefaultAsync(request => request.HoldId == holdId && request.ApprovedAt == null, ct);

    /// <inheritdoc />
    public async Task<bool> Exists(Guid requestId, CancellationToken ct) =>
        await dbContext.DocumentHoldReleaseRequests.AnyAsync(request => request.Id == requestId, ct);

    /// <inheritdoc />
    public void Add(DocumentHoldReleaseRequest request) => dbContext.DocumentHoldReleaseRequests.Add(request);

    /// <inheritdoc />
    public void Remove(DocumentHoldReleaseRequest request) => dbContext.DocumentHoldReleaseRequests.Remove(request);
}
