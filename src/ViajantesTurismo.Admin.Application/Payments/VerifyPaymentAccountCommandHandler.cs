using ViajantesTurismo.Admin.Application.Idempotency;
using System.Text.Json;
using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Executes the VerifyPaymentAccount lifecycle action with optimistic concurrency and durable idempotency.</summary>
public sealed class VerifyPaymentAccountCommandHandler(PaymentAccountOperations executor, TimeProvider clock, StaffingReader staffing) : ICommandHandler<VerifyPaymentAccountCommand, Result<Guid>>
{
    /// <summary>Applies the requested lifecycle change.</summary>
    public async ValueTask<Result<Guid>> Handle(VerifyPaymentAccountCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var input = command.Input;
        if (!Enum.IsDefined(input.Method))
        {
            return PaymentAccountErrors.Invalid("Method").ConvertError<Guid>();
        }
        var fingerprint = ApplicationRequestFingerprint.Create(command.AccountId.ToString("N"), command.ActorId, JsonSerializer.Serialize(input, PaymentAccountContractJsonContext.Default.VerifyPaymentAccountDto));
        var activeStaff = await staffing.ForDecision(command.ActorId, ct);
        return await executor.Change(command.AccountId, command.OperationScope, command.IdempotencyKey, fingerprint, account => account.Verify(input.ExpectedVersion, command.ActorId, clock.GetUtcNow(), PaymentAccountMappings.Map(input.Method), input.CheckedAt, input.IndependentCheckAttested, input.Confirmed, activeStaff), ct);
    }
}
