using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Operations;

/// <summary>Validates operator intent before a messaging control reaches durable storage.</summary>
/// <param name="store">The store that applies the control and appends its audit.</param>
public sealed class ApplyMessagingControlCommandHandler(IMessagingControlStore store)
    : ICommandHandler<ApplyMessagingControlCommand, Result<MessagingControlResult>>
{
    /// <summary>Applies a confirmed, explained control to one exactly identified message.</summary>
    public ValueTask<Result<MessagingControlResult>> Handle(ApplyMessagingControlCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!Enum.IsDefined(command.Action))
        {
            return ValueTask.FromResult(
                Result.NotFound(detail: "The messaging control was not found.").ConvertError<MessagingControlResult>());
        }

        var reason = command.Input.Reason?.Trim();
        if (!command.Input.Confirmed || command.Input.RequestId == Guid.Empty
            || string.IsNullOrEmpty(reason) || reason.Length > ContractConstants.MaxMessagingControlReasonLength
            || reason.Contains('\0', StringComparison.Ordinal)
            || !IsEventId(command.EventId)
            || string.IsNullOrWhiteSpace(command.ActorId) || command.ActorId.Length > DocumentAuditLimits.MaxActorIdLength)
        {
            return ValueTask.FromResult(Result.Invalid(
                detail: "The messaging control requires a request ID, confirmation, reason and exact event ID.",
                field: "messagingControl",
                message: "The messaging control is not valid.").ConvertError<MessagingControlResult>());
        }

        return store.Apply(command, reason, ct);
    }

    private static bool IsEventId(string? eventId) =>
        !string.IsNullOrWhiteSpace(eventId)
        && eventId.Length <= ContractConstants.MaxMessagingEventIdLength
        && !eventId.Any(char.IsControl);
}
