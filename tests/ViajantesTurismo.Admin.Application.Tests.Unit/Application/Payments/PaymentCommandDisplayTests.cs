using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects the redacted display of payment commands and the scope that their operation keys belong to.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentCommandDisplayTests
{
    [Theory]
    [InlineData(nameof(AllocateBookingPaymentCommand))]
    [InlineData(nameof(ReleaseBookingPaymentAllocationsCommand))]
    [InlineData(nameof(ApproveBookingPaymentQuoteCommand))]
    [InlineData(nameof(ApproveBookingPaymentRefundCommand))]
    [InlineData(nameof(ApproveBookingPaymentScheduleCommand))]
    [InlineData(nameof(ApproveBookingReceiptReconciliationCommand))]
    [InlineData(nameof(CorrectBookingPaymentRefundCommand))]
    [InlineData(nameof(ReverseBookingReceiptCommand))]
    [InlineData(nameof(WithdrawBookingFinancialApprovalCommand))]
    [InlineData(nameof(ReviewBookingFinancialRecordCommand))]
    [InlineData(nameof(RecordBookingReceiptCommand))]
    [InlineData(nameof(DraftBookingPaymentScheduleCommand))]
    [InlineData(nameof(DraftBookingPaymentQuoteCommand))]
    [InlineData(nameof(DraftBookingPaymentRefundCommand))]
    [InlineData(nameof(DraftBookingReceiptReconciliationCommand))]
    [InlineData(nameof(UpdatePaymentAccountCommand))]
    [InlineData(nameof(VerifyPaymentAccountCommand))]
    [InlineData(nameof(RetirePaymentAccountCommand))]
    [InlineData(nameof(ReviewPaymentAccountCommand))]
    [InlineData(nameof(WithdrawPaymentAccountVerificationCommand))]
    public void A_payment_command_hides_its_payload(string commandName)
    {
        // Arrange
        var command = PaymentCommandExamples.Create(commandName, Guid.CreateVersion7(), IdempotencyKey.From("sensitive-operation-key"));

        // Act
        var display = command.ToString();

        // Assert
        display.ShouldBe(commandName + " [redacted]");
    }

    [Fact]
    public void An_operation_key_belongs_to_one_operation_on_one_booking_or_revision()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), bookingId, Guid.CreateVersion7(), 1);
        var key = IdempotencyKey.From("sensitive-operation-key");
        var change = PaymentApplicationInputs.Change(1, FinancialReasonDto.InstructionFinalized);
        var review = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = 1, ChangesRequested = false };
        var input = new GeneratePaymentInstructionsDto { ExpectedVersion = 1, AccountId = target.AccountId, ExpectedAccountVersion = 1, InstallmentIds = [] };

        // Act
        string[] scopes =
        [
            new GeneratePaymentInstructionsCommand(bookingId, null, input, "actor", key).OperationScope,
            new ApprovePaymentInstructionsCommand(target, change, "actor", key).OperationScope,
            new FinalizePaymentInstructionsCommand(target, change, "actor", key).OperationScope,
            new VoidPaymentInstructionsCommand(target, change, "actor", key).OperationScope,
            new WithdrawPaymentInstructionApprovalCommand(target, change, "actor", key).OperationScope,
            new ReviewPaymentInstructionsCommand(target, review, "actor", key).OperationScope,
        ];

        // Assert
        scopes.ShouldBe([
            $"payment-instructions:generate:{bookingId:N}",
            $"payment-instruction:Approved:{target.DocumentId:N}",
            $"payment-instruction:Finalized:{target.DocumentId:N}",
            $"payment-instruction:Voided:{target.DocumentId:N}",
            $"payment-instruction:ApprovalWithdrawn:{target.DocumentId:N}",
            $"payment-instruction:review:{target.DocumentId:N}",
        ]);
    }
}
