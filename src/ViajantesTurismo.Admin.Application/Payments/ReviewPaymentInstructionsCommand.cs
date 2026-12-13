using SharedKernel.BuildingBlocks;
using SharedKernel.Idempotency;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Requests the explicit ReviewPaymentInstructions action for one immutable document revision.</summary>
public sealed record ReviewPaymentInstructionsCommand(PaymentInstructionTarget Target, ReviewPaymentInstructionsDto Input, string ActorId, IdempotencyKey IdempotencyKey)
    : RedactedDisplayRecord, ICommand<Result<Guid>>
{
    /// <summary>Gets the durable idempotency scope for this operation.</summary>
    internal string OperationScope => "payment-instruction:review:" + Target.DocumentId.ToString("N");
}
