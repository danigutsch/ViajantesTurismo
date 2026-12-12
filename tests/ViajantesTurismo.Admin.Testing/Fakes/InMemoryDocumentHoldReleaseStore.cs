using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Testing.Fakes;

/// <summary>Keeps hold release requests in memory; added requests are visible immediately, as after a save.</summary>
public sealed class InMemoryDocumentHoldReleaseStore : IDocumentHoldReleaseStore
{
    private readonly List<DocumentHoldReleaseRequest> _requests = [];

    /// <summary>Gets the stored requests in insertion order.</summary>
    public IReadOnlyList<DocumentHoldReleaseRequest> Requests => _requests.AsReadOnly();

    /// <inheritdoc />
    public Task<DocumentHoldReleaseRequest?> FindPending(Guid holdId, CancellationToken ct) =>
        Task.FromResult(_requests.SingleOrDefault(request => request.HoldId == holdId && request.IsPending));

    /// <inheritdoc />
    public Task<bool> Exists(Guid requestId, CancellationToken ct) => Task.FromResult(_requests.Exists(request => request.Id == requestId));

    /// <inheritdoc />
    public void Add(DocumentHoldReleaseRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _requests.Add(request);
    }

    /// <inheritdoc />
    public void Remove(DocumentHoldReleaseRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        _requests.Remove(request);
    }
}
