namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Reports whether the Admin Branding projection is fenced for recovery and the watermark it holds.</summary>
public sealed record GetBrandingProjectionRecoveryDto
{
    /// <summary>Gets whether the projection is fenced and waiting for an authorized reseed.</summary>
    public required bool IsRecovering
    {
        get; init;
    }

    /// <summary>Gets when recovery began, when recovering.</summary>
    public DateTimeOffset? RecoveringSince
    {
        get; init;
    }

    /// <summary>Gets the source epoch of the applied projection, or null when no projection is held.</summary>
    public Guid? SourceEpoch
    {
        get; init;
    }

    /// <summary>Gets the source revision of the applied projection, or null when no projection is held.</summary>
    public long? SourceRevision
    {
        get; init;
    }

    /// <summary>Gets the reseed authorization waiting for delivery, if any.</summary>
    public BrandingReseedAuthorizationDto? AuthorizedReseed
    {
        get; init;
    }
}
