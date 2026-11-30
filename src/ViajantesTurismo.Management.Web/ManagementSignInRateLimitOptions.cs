namespace ViajantesTurismo.Management.Web;

/// <summary>Deployment-configured limit of the sign-in starts one remote address may make.</summary>
internal sealed class ManagementSignInRateLimitOptions
{
    /// <summary>The configuration section the options bind from.</summary>
    internal const string SectionName = "Security:RateLimiting:SignIn";

    /// <summary>The largest limit a deployment may configure.</summary>
    internal const int MaxPermitsPerMinute = 6000;

    /// <summary>
    /// Gets the sign-in starts one remote address may make per minute. A deployment whose staff share one address, or a
    /// test run that signs in many browsers from one machine, raises it.
    /// </summary>
    public int PermitsPerMinute { get; init; } = ManagementWebRateLimiting.LoginPermitLimit;
}
