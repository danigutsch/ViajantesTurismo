using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Requests an unverified recipient draft; actor identity comes from the authenticated principal.</summary>
public sealed record CreatePaymentAccountCommand(CreatePaymentAccountDto Input, string ActorId, IdempotencyKey IdempotencyKey)
    : RedactedDisplayRecord, ICommand<Result<Guid>>
{
    /// <summary>The durable idempotency scope for a new payment account.</summary>
    internal const string OperationScope = "payment-account:create";
}
