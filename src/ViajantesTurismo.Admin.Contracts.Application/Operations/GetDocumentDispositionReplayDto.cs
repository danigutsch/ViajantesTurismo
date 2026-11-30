namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Summarizes, in counts and document lineage identifiers only, what a disposition history replay changed in a restored database.</summary>
public sealed record GetDocumentDispositionReplayDto
{
    /// <summary>Gets the completeness point of the watermark that bounded the replay.</summary>
    public required DateTimeOffset CompleteThrough
    {
        get; init;
    }

    /// <summary>Gets the entries whose change the restore lacked and now has.</summary>
    public required int Applied
    {
        get; init;
    }

    /// <summary>Gets the entries whose change the restore already had.</summary>
    public required int AlreadyApplied
    {
        get; init;
    }

    /// <summary>Gets the entries the history of the restore already held; a repeated replay reports every entry here.</summary>
    public required int AlreadyPresent
    {
        get; init;
    }

    /// <summary>Gets the recorded finalizations the restore could not reproduce.</summary>
    public required int RegenerationRequired
    {
        get; init;
    }

    /// <summary>Gets the counts of each kind the replay applied, in kind name order.</summary>
    public required IReadOnlyList<DocumentDispositionReplayKindDto> Kinds
    {
        get; init;
    }

    /// <summary>Gets the document lineages whose recorded finalization the restore could not reproduce; regenerate their documents.</summary>
    public required IReadOnlyList<Guid> RegenerationLineageIds
    {
        get; init;
    }
}
