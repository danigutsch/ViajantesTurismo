namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Requests a confirmed authorization of the reseed event that ends Branding projection recovery.</summary>
public sealed record CreateBrandingReseedAuthorizationDto
{
    /// <summary>Gets the identifier reused when retrying the same request.</summary>
    public Guid RequestId
    {
        get; init;
    }

    /// <summary>Gets whether the Admin confirmed the exact reseed identity.</summary>
    public bool Confirmed
    {
        get; init;
    }

    /// <summary>Gets the reason to retain in the recovery audit.</summary>
    public string? Reason
    {
        get; init;
    }

    /// <summary>Gets the source backup or incident reference to retain in the recovery audit.</summary>
    public string? IncidentReference
    {
        get; init;
    }

    /// <summary>Gets the source epoch the Admin read from the projection, or null when no projection is held.</summary>
    public Guid? ExpectedSourceEpoch
    {
        get; init;
    }

    /// <summary>Gets the source revision the Admin read from the projection, or null when no projection is held.</summary>
    public long? ExpectedSourceRevision
    {
        get; init;
    }

    /// <summary>Gets the envelope identity Branding published for the reseed.</summary>
    public Guid EventId
    {
        get; init;
    }

    /// <summary>Gets the source epoch the reseed carries.</summary>
    public Guid TargetSourceEpoch
    {
        get; init;
    }

    /// <summary>Gets the source revision the reseed carries.</summary>
    public long TargetSourceRevision
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "CreateBrandingReseedAuthorizationDto [redacted]";
}
