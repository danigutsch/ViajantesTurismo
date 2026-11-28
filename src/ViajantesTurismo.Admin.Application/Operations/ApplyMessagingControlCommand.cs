using SharedKernel.Mediator;
using SharedKernel.Mediator.Transactions;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Operations;

/// <summary>Applies one confirmed and audited control to a single durable message.</summary>
/// <param name="Action">The requested control.</param>
/// <param name="EventId">The exact stored event identifier.</param>
/// <param name="Input">The caller's confirmation, request ID and reason.</param>
/// <param name="ActorId">The subject from the authenticated principal.</param>
public sealed record ApplyMessagingControlCommand(
    MessagingControlAction Action,
    string EventId,
    CreateMessagingControlDto Input,
    string ActorId) : ICommand<Result<MessagingControlResult>>, ITransactionLockDeclaration
{
    private const string RequestLockPrefix = "admin:messaging-control:";

    IReadOnlyList<string> ITransactionLockDeclaration.TransactionLocks =>
        [string.Concat(RequestLockPrefix, Input.RequestId.ToString("N"))];

    /// <inheritdoc />
    public override string ToString() => "ApplyMessagingControlCommand [redacted]";
}
