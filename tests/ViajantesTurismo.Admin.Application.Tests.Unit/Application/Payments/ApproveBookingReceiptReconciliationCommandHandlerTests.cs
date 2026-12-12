using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>
/// Protects reconciliation approval: credit is applied only on a confirmed decision, and an exact receipt needs a finalized instruction settled after it.
/// </summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class ApproveBookingReceiptReconciliationCommandHandlerTests
{
    [Fact]
    public async Task Approving_an_excess_receipt_pays_the_installment_and_keeps_the_excess_as_unallocated_credit()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var reconciliation = BookingPaymentTestData.DraftExcessReconciliation(scenario, scenario.Payments.ApproveSchedule());
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExcessReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(0m);
        scenario.Payments.History.UnallocatedEuroCredit.ShouldBe(20m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task With_two_active_staff_the_creator_cannot_approve_their_own_reconciliation()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var reconciliation = BookingPaymentTestData.DraftExcessReconciliation(scenario, scenario.Payments.ApproveSchedule());
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExcessReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Payments.Booking.RemainingBalance.ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, "reason")]
    [InlineData(FinancialReasonDto.ExcessReceipt, false, "approval")]
    [InlineData(FinancialReasonDto.ExactReceipt, true, "frozenReceiptEvidence")]
    public async Task A_reconciliation_without_a_defined_confirmed_reason_or_exact_receipt_evidence_credits_nothing(
        FinancialReasonDto reason, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var reconciliation = BookingPaymentTestData.DraftExcessReconciliation(scenario, scenario.Payments.ApproveSchedule());
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_exact_receipt_settled_after_the_instruction_was_finalized_pays_the_booking_in_full()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedAccount(), installment, quoteId: null, ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);
        scenario.Clock.CurrentInstant = PaymentScenario.Now.AddHours(1);
        var reconciliation = BookingPaymentTestData.DraftInstructedReconciliation(
            scenario, installment, documentId, snapshot.Terms.Reference, settledAt: PaymentScenario.Now.AddMinutes(30));
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExactReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(0m);
        scenario.Payments.Booking.AmountPaid.ShouldBe(100m);
        scenario.Payments.Booking.PaymentStatus.ShouldBe(PaymentStatus.Paid);
        scenario.Payments.History.UnallocatedEuroCredit.ShouldBe(0m);
    }

    [Fact]
    public async Task An_exact_receipt_settled_before_the_instruction_was_finalized_is_not_frozen_evidence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedAccount(), installment, quoteId: null, ct);
        scenario.Clock.CurrentInstant = PaymentScenario.Now.AddMinutes(10);
        await scenario.ApproveAndFinalize(documentId, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);
        var reconciliation = BookingPaymentTestData.DraftInstructedReconciliation(
            scenario, installment, documentId, snapshot.Terms.Reference, settledAt: PaymentScenario.Now.AddMinutes(5));
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExactReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["frozenReceiptEvidence"]);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
    }

    [Fact]
    public async Task An_exact_receipt_against_an_instruction_that_was_never_finalized_is_not_frozen_evidence()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var documentId = await scenario.GenerateInstruction(scenario.AddVerifiedAccount(), installment, quoteId: null, ct);
        var snapshot = await scenario.Snapshot(documentId, ct);
        var reconciliation = BookingPaymentTestData.DraftInstructedReconciliation(scenario, installment, documentId, snapshot.Terms.Reference, settledAt: PaymentScenario.Now);
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExactReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["frozenReceiptEvidence"]);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
    }

    [Fact]
    public async Task A_reconciliation_linked_to_an_instruction_whose_snapshot_is_gone_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var reconciliation = BookingPaymentTestData.DraftInstructedReconciliation(scenario, installment, Guid.CreateVersion7(), "transfer", settledAt: PaymentScenario.Now);
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(
            scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.MismatchedReceipt);
        var command = new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["instruction"]);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
