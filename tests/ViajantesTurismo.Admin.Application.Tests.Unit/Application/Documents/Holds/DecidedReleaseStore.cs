using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

/// <summary>Returns one request as pending even after it was decided, as when an approval wins a race with a withdrawal.</summary>
/// <param name="request">The request the store returns for its hold.</param>
internal sealed class DecidedReleaseStore(DocumentHoldReleaseRequest request) : IDocumentHoldReleaseStore
{
    /// <summary>Gets whether the request was removed.</summary>
    public bool Removed
    {
        get;
        private set;
    }

    /// <inheritdoc />
    public Task<DocumentHoldReleaseRequest?> FindPending(Guid holdId, CancellationToken ct) =>
        Task.FromResult(request.HoldId == holdId ? request : null);

    /// <inheritdoc />
    public Task<bool> Exists(Guid requestId, CancellationToken ct) => Task.FromResult(request.Id == requestId);

    /// <inheritdoc />
    public void Add(DocumentHoldReleaseRequest request) => throw new InvalidOperationException("The store accepts no new request.");

    /// <inheritdoc />
    public void Remove(DocumentHoldReleaseRequest request) => Removed = true;
}
