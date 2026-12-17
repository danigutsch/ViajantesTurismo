using SharedKernel.Branding.Projection;
using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Authorizes a reseed through the recovery service and audits the Admin who authorized it.</summary>
public sealed class AuthorizeBrandingReseedCommandHandler(
    BrandingProjectionRecoveryService recovery,
    IBrandingRecoveryActionStore actions,
    TimeProvider timeProvider) : ICommandHandler<AuthorizeBrandingReseedCommand, Result>
{
    /// <summary>
    /// Records the one-shot authorization. A repeated request succeeds even after the reseed completed; a refused one
    /// changes nothing.
    /// </summary>
    /// <param name="command">The confirmed request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Success, or the typed reason the request was refused.</returns>
    public async ValueTask<Result> Handle(AuthorizeBrandingReseedCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var input = command.Input;
        if (!input.Confirmed || input.RequestId == Guid.Empty
            || !BrandingRecoveryInput.TryNormalizeText(input.Reason, out var reason)
            || !BrandingRecoveryInput.TryNormalizeText(input.IncidentReference, out var incidentReference)
            || !BrandingRecoveryInput.IsRecordableActor(command.ActorId))
        {
            return BrandingRecoveryErrors.InvalidRequest();
        }

        var request = new BrandingReseedRequest(
            input.ExpectedSourceEpoch,
            input.ExpectedSourceRevision,
            input.EventId,
            input.TargetSourceEpoch,
            input.TargetSourceRevision,
            reason,
            incidentReference,
            command.ActorId);
        var action = BrandingRecoveryAction.ReseedAuthorized(input.RequestId, request, timeProvider.GetUtcNow());
        var accepted = await actions.Find(action.RequestId, ct);
        if (accepted is not null)
        {
            return accepted.IsRepeatedBy(action) ? Result.Ok() : BrandingRecoveryErrors.RequestIdInUse();
        }

        var authorized = await recovery.AuthorizeReseed(request, ct);
        if (!authorized.IsSuccess)
        {
            return authorized;
        }

        await actions.Record(action, ct);
        return Result.Ok();
    }
}
