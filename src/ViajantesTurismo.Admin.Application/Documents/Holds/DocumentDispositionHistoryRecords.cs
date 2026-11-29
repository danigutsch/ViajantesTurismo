using SharedKernel.DispositionHold;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents.Holds;

/// <summary>Turns a placed or released hold into its disposition history entry; a hold that cannot form one is a programming error.</summary>
internal static class DocumentDispositionHistoryRecords
{
    /// <summary>Returns the placement entry of a hold on the lineage.</summary>
    /// <param name="hold">The placed hold.</param>
    /// <param name="lineageId">The lineage it restrains.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Placed(Hold hold, Guid lineageId)
    {
        ArgumentNullException.ThrowIfNull(hold);

        var entry = DocumentDispositionEntry.HoldPlaced(new DocumentHoldPlacement(
            hold.Id,
            lineageId,
            hold.Basis.ToString(),
            hold.PurposeCode,
            hold.AuthorityReference,
            hold.PlacedBy,
            hold.PlacedAt,
            hold.EffectiveFrom,
            hold.ReviewDueAt,
            hold.ExpiresAt));
        return entry.IsSuccess ? entry.Value : throw new InvalidOperationException("A placed hold could not form its disposition history entry.");
    }

    /// <summary>Returns the release entry of a released hold on the lineage.</summary>
    /// <param name="hold">The released hold.</param>
    /// <param name="lineageId">The lineage it restrained.</param>
    /// <returns>The entry.</returns>
    public static DocumentDispositionEntry Released(Hold hold, Guid lineageId)
    {
        ArgumentNullException.ThrowIfNull(hold);

        if (hold is not { ReleasedBy: { } releasedBy, ReleaseReasonCode: { } reasonCode, ReleasedAt: { } releasedAt })
        {
            throw new InvalidOperationException("Only a released hold has a release history entry.");
        }

        var entry = DocumentDispositionEntry.HoldReleased(hold.Id, lineageId, releasedBy, reasonCode, releasedAt);
        return entry.IsSuccess ? entry.Value : throw new InvalidOperationException("A released hold could not form its disposition history entry.");
    }
}
