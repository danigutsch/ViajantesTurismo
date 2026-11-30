namespace ViajantesTurismo.Admin.Infrastructure.Documents;

/// <summary>Names the Admin schema that holds only the append-only document disposition history and its watermarks.</summary>
internal static class DispositionHistorySchema
{
    /// <summary>The schema name; a dedicated schema lets an export or replica read the history without other Admin data.</summary>
    public const string Name = "disposition_history";

    /// <summary>The append-only table of hold and removal entries.</summary>
    public const string EntriesTable = "entries";

    /// <summary>The append-only table of completeness watermarks.</summary>
    public const string WatermarksTable = "watermarks";

    /// <summary>The check that a placement entry carries every field needed to re-establish its hold.</summary>
    public const string HoldPlacementCheck = "CK_entries_HoldPlacementComplete";

    /// <summary>The check that a hold entry names its lineage and actor.</summary>
    public const string HoldChangeCheck = "CK_entries_HoldChangeAttributed";

    /// <summary>The check that an idempotency purge entry names the scope and key of the removed entry.</summary>
    public const string IdempotencyPurgeCheck = "CK_entries_IdempotencyPurgeNamed";

    /// <summary>The check that a release request entry names its request, lineage and actor, and a proposal its reason and staff count.</summary>
    public const string HoldReleaseRequestCheck = "CK_entries_HoldReleaseRequestNamed";

    /// <summary>The check that a finalization entry names its lineage, the digest of the sealed artifact and its reason code.</summary>
    public const string RevisionFinalizedCheck = "CK_entries_RevisionFinalizedNamed";

    /// <summary>The check that a data-subject request entry names the subject's customer, the right exercised and the actor.</summary>
    public const string SubjectRequestCheck = "CK_entries_SubjectRequestNamed";
}
