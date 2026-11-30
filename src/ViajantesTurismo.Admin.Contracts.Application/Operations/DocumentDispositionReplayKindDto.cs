namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Counts what a disposition history replay did with the entries of one kind.</summary>
public sealed record DocumentDispositionReplayKindDto
{
    /// <summary>Gets the name of the disposition kind.</summary>
    public required string Kind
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

    /// <summary>Gets the recorded finalizations the restore could not reproduce.</summary>
    public required int RegenerationRequired
    {
        get; init;
    }
}
