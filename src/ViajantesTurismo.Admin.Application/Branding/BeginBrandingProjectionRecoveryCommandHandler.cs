using SharedKernel.Branding.Projection;
using SharedKernel.Mediator;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Application.Branding;

/// <summary>Begins Branding projection recovery through the recovery service and audits the Admin who began it.</summary>
public sealed class BeginBrandingProjectionRecoveryCommandHandler(
    BrandingProjectionRecoveryService recovery,
    IBrandingRecoveryActionStore actions,
    TimeProvider timeProvider) : ICommandHandler<BeginBrandingProjectionRecoveryCommand, Result>
{
    /// <summary>Raises the fence once; a repeated request and a request during recovery succeed without another change.</summary>
    /// <param name="command">The confirmed request.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>Success, or the typed reason the request was refused.</returns>
    public async ValueTask<Result> Handle(BeginBrandingProjectionRecoveryCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var input = command.Input;
        if (!input.Confirmed || input.RequestId == Guid.Empty
            || !BrandingRecoveryInput.TryNormalizeText(input.Reason, out var reason)
            || !BrandingRecoveryInput.IsRecordableActor(command.ActorId))
        {
            return BrandingRecoveryErrors.InvalidRequest();
        }

        var action = BrandingRecoveryAction.Started(input.RequestId, command.ActorId, reason, timeProvider.GetUtcNow());
        var accepted = await actions.Find(action.RequestId, ct);
        if (accepted is not null)
        {
            return accepted.IsRepeatedBy(action) ? Result.Ok() : BrandingRecoveryErrors.RequestIdInUse();
        }

        if (await recovery.Begin(reason, ct))
        {
            await actions.Record(action, ct);
        }

        return Result.Ok();
    }
}
