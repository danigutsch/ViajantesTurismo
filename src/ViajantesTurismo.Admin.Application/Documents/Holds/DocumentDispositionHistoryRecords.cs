using SharedKernel.DispositionHold;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>
/// Turns a placed or released hold, a requested or withdrawn release, or a finalized or voided revision into its disposition
/// history entry; a change that cannot form one is a programming error.
/// </summary>
internal static class DocumentDispositionHistoryRecords
{
    /// <summary>Returns the placement entry of a hold on the lineage.</summary>
    /// <param name="hold">The placed hold.</param>
    /// <param name="lineageId">The lineage it restrains.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Placed(Hold hold, Guid lineageId)
    {
        ArgumentNullException.ThrowIfNull(hold);

        return Required(
            DocumentDispositionEntry.HoldPlaced(new DocumentHoldPlacement(
                hold.Id,
                lineageId,
                hold.Basis.ToString(),
                hold.PurposeCode,
                hold.AuthorityReference,
                hold.PlacedBy,
                hold.PlacedAt,
                hold.EffectiveFrom,
                hold.ReviewDueAt,
                hold.ExpiresAt)),
            "A placed hold could not form its disposition history entry.");
    }

    /// <summary>Returns the entry of a release request, whether it is pending or was approved at once.</summary>
    /// <param name="request">The release request.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Proposed(DocumentHoldReleaseRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Required(
            DocumentDispositionEntry.HoldReleaseProposed(request.ToProposal()),
            "A hold release request could not form its disposition history entry.");
    }

    /// <summary>Returns the entry of a withdrawn release request.</summary>
    /// <param name="request">The withdrawn request.</param>
    /// <param name="withdrawnBy">The opaque withdrawing actor.</param>
    /// <param name="withdrawnAt">When the request was withdrawn, in UTC.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Withdrawn(DocumentHoldReleaseRequest request, string withdrawnBy, DateTimeOffset withdrawnAt)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Required(
            DocumentDispositionEntry.HoldReleaseWithdrawn(request.HoldId, request.DocumentLineageId, request.Id, withdrawnBy, withdrawnAt),
            "A withdrawn hold release request could not form its disposition history entry.");
    }

    /// <summary>Returns the release entry of a hold that an approved request released, naming the request and its approval staff count.</summary>
    /// <param name="hold">The released hold.</param>
    /// <param name="request">The approved request that released it.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Released(Hold hold, DocumentHoldReleaseRequest request)
    {
        ArgumentNullException.ThrowIfNull(hold);
        ArgumentNullException.ThrowIfNull(request);

        if (hold is not { ReleasedBy: { } releasedBy, ReleaseReasonCode: { } reasonCode, ReleasedAt: { } releasedAt }
            || request.ApprovalActiveStaffCount is not { } staffCount)
        {
            throw new InvalidOperationException("Only a hold released by an approved request has a release history entry.");
        }

        return Required(
            DocumentDispositionEntry.HoldReleased(hold.Id, request.DocumentLineageId, releasedBy, reasonCode, releasedAt, request.Id, staffCount),
            "A released hold could not form its disposition history entry.");
    }

    /// <summary>Returns the entry of a revision that was just finalized: identifiers, the content digest and a reason code.</summary>
    /// <param name="document">The document that owns the revision.</param>
    /// <param name="revisionId">The finalized revision.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Finalized(TravelDocument document, Guid revisionId)
    {
        ArgumentNullException.ThrowIfNull(document);

        return Required(document.DescribeFinalization(revisionId), "A finalized revision could not form its disposition history entry.");
    }

    /// <summary>Returns the entry of a revision that was just voided: identifiers, the classified reason and the time.</summary>
    /// <param name="document">The document that owns the revision.</param>
    /// <param name="revisionId">The voided revision.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Voided(TravelDocument document, Guid revisionId)
    {
        ArgumentNullException.ThrowIfNull(document);

        return Required(document.DescribeVoid(revisionId), "A voided revision could not form its disposition history entry.");
    }

    private static DocumentDispositionEntry Required(Result<DocumentDispositionEntry> entry, string failure) =>
        entry.IsSuccess ? entry.Value : throw new InvalidOperationException(failure);
}
