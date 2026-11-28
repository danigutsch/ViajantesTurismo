namespace ViajantesTurismo.Admin.Domain.Privacy;

/// <summary>
/// Decides what an approved erasure may change. A disposition hold on any of the subject's document lineages refuses the
/// whole erasure. Otherwise unfinalized document revisions are erased and finalized, superseded and voided revisions are
/// kept as a retention exception.
/// </summary>
public sealed class SubjectErasurePlan
{
    private SubjectErasurePlan(SubjectRequestRefusalReason? refusal, IReadOnlyList<Guid> draftRevisionIds, int retainedFinalizedRevisions)
    {
        Refusal = refusal;
        DraftRevisionIds = draftRevisionIds;
        RetainedFinalizedRevisions = retainedFinalizedRevisions;
    }

    /// <summary>Gets the retention exception that refuses the erasure, or <see langword="null" /> when it may proceed.</summary>
    public SubjectRequestRefusalReason? Refusal
    {
        get;
    }

    /// <summary>Gets the unfinalized document revisions to erase.</summary>
    public IReadOnlyList<Guid> DraftRevisionIds
    {
        get;
    }

    /// <summary>Gets the number of finalized revisions kept as a retention exception.</summary>
    public int RetainedFinalizedRevisions
    {
        get;
    }

    /// <summary>Plans the erasure of the inventory given the lineages a disposition hold restrains.</summary>
    /// <param name="inventory">The subject's records.</param>
    /// <param name="heldLineageIds">The subject's lineages a hold restrains at decision time.</param>
    /// <returns>The plan.</returns>
    public static SubjectErasurePlan For(SubjectRecordInventory inventory, IReadOnlySet<Guid> heldLineageIds)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(heldLineageIds);

        if (inventory.DocumentLineageIds.Any(heldLineageIds.Contains))
        {
            return new SubjectErasurePlan(SubjectRequestRefusalReason.DispositionHold, [], 0);
        }

        return new SubjectErasurePlan(
            null,
            [.. inventory.Documents.Where(document => !document.IsFinalized).Select(document => document.DocumentId)],
            inventory.Documents.Count(document => document.IsFinalized));
    }

    /// <summary>Returns the outcome once the plan was carried out.</summary>
    /// <param name="erasedDraftRevisions">The number of unfinalized revisions actually erased.</param>
    /// <returns>The refusal, or the counts of the carried-out erasure.</returns>
    public SubjectErasureOutcome Complete(int erasedDraftRevisions) =>
        Refusal is { } refusal ? SubjectErasureOutcome.Refused(refusal) : SubjectErasureOutcome.Erased(erasedDraftRevisions, RetainedFinalizedRevisions);
}
