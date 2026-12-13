using ViajantesTurismo.Admin.Application.Operations;

namespace ViajantesTurismo.Admin.Infrastructure.Operations;

/// <summary>Records one accepted messaging control without the message body, stored error or claim owner.</summary>
/// <param name="RequestId">The stable command request identifier.</param>
/// <param name="Action">The accepted control.</param>
/// <param name="EventId">The exact stored event identifier.</param>
/// <param name="ActorId">The authenticated operator subject.</param>
/// <param name="Reason">The operator-entered private reason.</param>
/// <param name="OccurredAtUtc">The time the control was applied.</param>
internal sealed record MessagingControlAudit(
    Guid RequestId,
    MessagingControlAction Action,
    string EventId,
    string ActorId,
    string Reason,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>When the delivery that a requeue released had failed for the last time, or <see langword="null" /> for another control.</summary>
    public DateTimeOffset? ReleasedFailureAt
    {
        get; init;
    }

    /// <summary>Checks whether the same actor replayed the exact accepted intent.</summary>
    internal bool Matches(ApplyMessagingControlCommand command, string reason) =>
        Action == command.Action
        && string.Equals(EventId, command.EventId, StringComparison.Ordinal)
        && string.Equals(ActorId, command.ActorId, StringComparison.Ordinal)
        && string.Equals(Reason, reason, StringComparison.Ordinal);

    /// <inheritdoc />
    public override string ToString() => "MessagingControlAudit [redacted]";
}
