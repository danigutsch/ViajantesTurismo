namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Identifies the one reseed event an Admin authorized to end Branding projection recovery.</summary>
public sealed record BrandingReseedAuthorizationDto
{
    /// <summary>Gets the envelope identity of the authorized reseed.</summary>
    public required Guid EventId
    {
        get; init;
    }

    /// <summary>Gets the source epoch the reseed carries.</summary>
    public required Guid SourceEpoch
    {
        get; init;
    }

    /// <summary>Gets the source revision the reseed carries.</summary>
    public required long SourceRevision
    {
        get; init;
    }

    /// <summary>Gets when the reseed was authorized.</summary>
    public required DateTimeOffset AuthorizedAt
    {
        get; init;
    }
}
