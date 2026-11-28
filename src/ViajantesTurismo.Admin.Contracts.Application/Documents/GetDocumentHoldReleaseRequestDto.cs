namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>A pending request to release a hold, which stays in effect until a different active staff member approves it.</summary>
public sealed record GetDocumentHoldReleaseRequestDto
{
    /// <summary>Gets the opaque identifier of the actor who requested the release.</summary>
    public required string ProposedBy
    {
        get; init;
    }

    /// <summary>Gets when the release was requested.</summary>
    public required DateTimeOffset ProposedAt
    {
        get; init;
    }

    /// <summary>Gets the opaque reason code recorded with the release.</summary>
    public required string ReasonCode
    {
        get; init;
    }

    /// <summary>Gets the active staff count read when the release was requested.</summary>
    public required int ActiveStaffCount
    {
        get; init;
    }
}
