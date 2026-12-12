namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Stores hold release requests, of which a hold has at most one pending. A withdrawn request is removed.</summary>
public interface IDocumentHoldReleaseStore
{
    /// <summary>Loads the pending release request of a hold for a decision.</summary>
    /// <param name="holdId">The hold identifier.</param>
    /// <param name="ct">A token that can cancel the operation.</param>
    /// <returns>The pending request, or <see langword="null" /> when none is pending.</returns>
    Task<DocumentHoldReleaseRequest?> FindPending(Guid holdId, CancellationToken ct);

    /// <summary>Returns whether a release request with the identifier is stored, decided or not.</summary>
    /// <param name="requestId">The release request identifier.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Whether the request exists.</returns>
    Task<bool> Exists(Guid requestId, CancellationToken ct);

    /// <summary>Stages a new release request.</summary>
    /// <param name="request">The request to add.</param>
    void Add(DocumentHoldReleaseRequest request);

    /// <summary>Stages the removal of a withdrawn release request.</summary>
    /// <param name="request">The pending request to remove.</param>
    void Remove(DocumentHoldReleaseRequest request);
}
