using SharedKernel.Branding.Projection;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Reads the recovery state and watermark an Admin needs before beginning recovery or authorizing a reseed.</summary>
public sealed class BrandingProjectionRecoveryReader(IBrandingProjectionStore store)
{
    /// <summary>Reads the fence, the applied watermark and any pending reseed authorization, without operator text.</summary>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The recovery state.</returns>
    public async Task<GetBrandingProjectionRecoveryDto> Read(CancellationToken ct)
    {
        var recovery = await store.GetRecovery(ct);
        var current = await store.GetCurrent(ct);
        return new GetBrandingProjectionRecoveryDto
        {
            IsRecovering = !recovery.IsReady,
            RecoveringSince = recovery.Since,
            SourceEpoch = current?.SourceEpoch,
            SourceRevision = current?.SourceRevision,
            AuthorizedReseed = recovery.Authorization is { } authorization
                ? new BrandingReseedAuthorizationDto
                {
                    EventId = authorization.EventId,
                    SourceEpoch = authorization.TargetEpoch,
                    SourceRevision = authorization.TargetRevision,
                    AuthorizedAt = authorization.AuthorizedAt,
                }
                : null,
        };
    }
}
