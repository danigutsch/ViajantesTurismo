namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Persisted limits for the Branding projection recovery fence and its audit.</summary>
public static class BrandingRecoveryLimits
{
    /// <summary>The maximum length of a recovery reason or incident reference.</summary>
    public const int MaxTextLength = 256;

    /// <summary>The maximum length of the authenticated subject recorded as the actor.</summary>
    public const int MaxActorIdLength = 128;
}
