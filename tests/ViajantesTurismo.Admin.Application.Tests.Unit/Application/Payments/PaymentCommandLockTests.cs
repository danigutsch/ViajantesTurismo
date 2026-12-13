using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Idempotency;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>
/// Protects the advisory lock names that serialize payment commands on their booking or account and on their operation, and their redacted display.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentCommandLockTests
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
    public void A_booking_financial_command_locks_its_booking_and_its_own_operation_and_hides_its_payload(string commandName)
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var key = IdempotencyKey.From("sensitive-operation-key");
        var operation = commandName[..^"Command".Length];
        var scope = "booking-payment:" + operation + ":" + bookingId.ToString("N");
        var command = PaymentCommandLockExamples.Create(commandName, bookingId, key);
        var unkeyed = PaymentCommandLockExamples.Create(commandName, bookingId, default);

        // Act
        var locks = command.TransactionLocks;
        var locksWithoutKey = unkeyed.TransactionLocks;
        var display = command.ToString();

        // Assert
        locks.ShouldBe([
            "admin:booking-finance:" + bookingId.ToString("N"),
            "admin:payment-operation:" + ApplicationRequestFingerprint.Create(scope, key.Value)
        ]);
        locksWithoutKey.ShouldBeEmpty();
        display.ShouldBe(commandName + " [redacted]");
    }

    [Theory]
    [InlineData(nameof(UpdatePaymentAccountCommand))]
    [InlineData(nameof(VerifyPaymentAccountCommand))]
    [InlineData(nameof(RetirePaymentAccountCommand))]
    [InlineData(nameof(ReviewPaymentAccountCommand))]
    [InlineData(nameof(WithdrawPaymentAccountVerificationCommand))]
    public void An_account_command_locks_its_account_and_its_own_operation_and_hides_its_payload(string commandName)
    {
        // Arrange
        var accountId = Guid.CreateVersion7();
        var key = IdempotencyKey.From("sensitive-operation-key");
        var operation = commandName[..^"Command".Length];
        var scope = "payment-account:" + operation + ":" + accountId.ToString("N");
        var command = PaymentCommandLockExamples.Create(commandName, accountId, key);
        var unkeyed = PaymentCommandLockExamples.Create(commandName, accountId, default);

        // Act
        var locks = command.TransactionLocks;
        var locksWithoutKey = unkeyed.TransactionLocks;
        var display = command.ToString();

        // Assert
        locks.ShouldBe([
            "admin:payment-account:" + accountId.ToString("N"),
            "admin:payment-operation:" + ApplicationRequestFingerprint.Create(scope, key.Value)
        ]);
        locksWithoutKey.ShouldBeEmpty();
        display.ShouldBe(commandName + " [redacted]");
        display.ShouldNotContain(PaymentCommandLockExamples.RecipientName, StringComparison.Ordinal);
    }

    [Fact]
    public void Account_creation_locks_only_its_operation_because_no_account_exists_yet()
    {
        // Arrange
        var key = IdempotencyKey.From("sensitive-operation-key");
        var input = new CreatePaymentAccountDto { Label = "label", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var command = new CreatePaymentAccountCommand(input, "actor", key);

        // Act
        var locks = command.TransactionLocks;

        // Assert
        locks.ShouldBe(["admin:payment-operation:" + ApplicationRequestFingerprint.Create("payment-account:create", key.Value)]);
    }

    [Fact]
    public void Instruction_generation_locks_the_booking_the_recipient_account_and_its_operation()
    {
        // Arrange
        var bookingId = Guid.CreateVersion7();
        var accountId = Guid.CreateVersion7();
        var key = IdempotencyKey.From("sensitive-operation-key");
        var input = new GeneratePaymentInstructionsDto { ExpectedVersion = 1, AccountId = accountId, ExpectedAccountVersion = 1, InstallmentIds = [] };
        var command = new GeneratePaymentInstructionsCommand(bookingId, null, input, "actor", key);

        // Act
        var locks = command.TransactionLocks;
        var display = command.ToString();

        // Assert
        locks.ShouldBe([
            "admin:booking-finance:" + bookingId.ToString("N"),
            "admin:payment-account:" + accountId.ToString("N"),
            "admin:payment-operation:" + ApplicationRequestFingerprint.Create("payment-instructions:generate:" + bookingId.ToString("N"), key.Value)
        ]);
        display.ShouldBe("GeneratePaymentInstructionsCommand [redacted]");
    }

    [Theory]
    [InlineData("Finalized")]
    [InlineData("Voided")]
    [InlineData("ApprovalWithdrawn")]
    [InlineData("review")]
    public void Instruction_lifecycle_commands_lock_the_booking_the_account_and_an_operation_scoped_to_the_revision(string operation)
    {
        // Arrange
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 1);
        var key = IdempotencyKey.From("sensitive-operation-key");
        var change = PaymentApplicationInputs.Change(1, FinancialReasonDto.InstructionFinalized);
        IPaymentCommand command = operation switch
        {
            "Finalized" => new FinalizePaymentInstructionsCommand(target, change, "actor", key),
            "Voided" => new VoidPaymentInstructionsCommand(target, change, "actor", key),
            "ApprovalWithdrawn" => new WithdrawPaymentInstructionApprovalCommand(target, change, "actor", key),
            _ => new ReviewPaymentInstructionsCommand(target, new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = 1, ChangesRequested = false }, "actor", key)
        };

        // Act
        var locks = command.TransactionLocks;

        // Assert
        locks.ShouldBe([
            "admin:booking-finance:" + target.BookingId.ToString("N"),
            "admin:payment-account:" + target.AccountId.ToString("N"),
            "admin:payment-operation:" + ApplicationRequestFingerprint.Create("payment-instruction:" + operation + ":" + target.DocumentId.ToString("N"), key.Value)
        ]);
    }

    [Fact]
    public void A_download_locks_the_booking_and_the_account_without_an_idempotent_operation()
    {
        // Arrange
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 1);
        var command = new DownloadPaymentInstructionsCommand(target, "actor");

        // Act
        var locks = command.TransactionLocks;

        // Assert
        locks.ShouldBe(["admin:booking-finance:" + target.BookingId.ToString("N"), "admin:payment-account:" + target.AccountId.ToString("N")]);
    }
}
