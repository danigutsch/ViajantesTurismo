using SharedKernel.Mediator;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Application.Staff;

namespace ViajantesTurismo.Admin.Application.Payments;

/// <summary>Executes ApproveBookingPaymentSchedule through the owning Tour and an atomic financial transaction.</summary>
public sealed class ApproveBookingPaymentScheduleCommandHandler(BookingPaymentOperations executor, TimeProvider clock, StaffingReader staffing) : ICommandHandler<ApproveBookingPaymentScheduleCommand, Result<Guid>>
{
    /// <summary>Validates and applies the explicit financial operation.</summary>
    public ValueTask<Result<Guid>> Handle(ApproveBookingPaymentScheduleCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);
        var input = command.Input;
        if (!Enum.IsDefined(input.Reason))
        {
            return ValueTask.FromResult(FinancialErrors.Invalid("reason").ConvertError<Guid>());
        }
        var fingerprint = PaymentCommandFingerprint.Create(command.BookingId, command.ScheduleId, command.ActorId, input, PaymentFinancialContractJsonContext.Default.ApproveFinancialRecordDto);
        return executor.Execute(command.BookingId, command.OperationScope, command.IdempotencyKey, fingerprint, async tour =>
        {
            var now = clock.GetUtcNow();
            var approval = FinancialApproval.Create(command.ActorId, now, FinancialMappings.Map(input.Reason), input.Confirmed);
            if (approval.IsFailure)
            {
                return approval.ConvertError<FinancialApproval, Guid>();
            }
            return tour.ApproveBookingPaymentSchedule(command.BookingId, input.ExpectedVersion, command.ScheduleId, approval.Value, await staffing.ForDecision(command.ActorId, ct));
        }, ct);
    }
}
