namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Describes what replaying one disposition history entry changed in a restored database.</summary>
public enum DocumentReplayOutcome
{
    /// <summary>The restored state lacked the change and now has it.</summary>
    Applied,

    /// <summary>The restored state already had the change, so nothing was altered.</summary>
    AlreadyApplied,

    /// <summary>The restored state contradicts the history, for example a released hold that is absent or a removed draft that is finalized.</summary>
    Missing,

    /// <summary>
    /// The restored state cannot reproduce a recorded finalization, so nothing was finalized and the document must be
    /// regenerated. The lineage is marked when the restore holds it.
    /// </summary>
    RegenerationRequired
}
