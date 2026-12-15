using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>
/// A sole Admin recovers from a stale record, drafted while two members were active, by drafting a new record after the
/// second member left and completing it alone.
/// </summary>
public sealed class SoleAdminStaleRecordRecoveryTests
{
    private static readonly TimeSpan AfterTheDeactivation = TimeSpan.FromHours(3);

    [Fact]
    public async Task A_new_quote_drafted_after_the_second_member_left_is_approved_alone_while_the_stale_quote_stays_pending()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        scenario.Payments.ApproveSchedule();
        var stale = StaffingAwareReviewTestData.DraftQuote(scenario.Payments);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        scenario.Clock.CurrentInstant = PaymentScenario.Now + AfterTheDeactivation;
        var terms = StaffingAwareReviewTestData.QuoteTermsAt(scenario.Clock.GetUtcNow());
        var fresh = scenario.Payments.Tour.DraftBookingPaymentQuote(scenario.BookingId, scenario.HistoryVersion, terms, false, "owner", scenario.Clock.GetUtcNow()).Value;
        var handler = new ApproveBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.QuoteAgreed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentQuoteCommand(scenario.BookingId, fresh, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.ApprovedQuote(fresh).ShouldNotBeNull();
        scenario.Payments.History.ApprovedQuote(stale).ShouldBeNull();
    }

    [Fact]
    public async Task A_new_refund_drafted_after_the_second_member_left_is_approved_alone()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        _ = BookingPaymentTestData.DraftRefund(scenario, receipt);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        scenario.Clock.CurrentInstant = PaymentScenario.Now + AfterTheDeactivation;
        var at = scenario.Clock.GetUtcNow();
        var fresh = scenario.Payments.Tour.DraftBookingPaymentRefund(scenario.BookingId, scenario.HistoryVersion, receipt, 50m, 0m, 50m, null, [], "return", at, "owner", at).Value;
        var handler = new ApproveBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.RefundPerformed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentRefundCommand(scenario.BookingId, fresh, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(50m);
    }

    [Fact]
    public async Task A_new_reconciliation_drafted_after_the_second_member_left_is_approved_alone()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var installment = scenario.Payments.ApproveSchedule();
        var receipt = scenario.Payments.RecordReceipt(120m, 0m, installment);
        _ = scenario.Payments.Tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 120m, null,
            [InstallmentAllocation.Create(installment.Id, 100m).Value], "owner", PaymentScenario.Now).Value;
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        scenario.Clock.CurrentInstant = PaymentScenario.Now + AfterTheDeactivation;
        var fresh = scenario.Payments.Tour.DraftBookingReceiptReconciliation(scenario.BookingId, scenario.HistoryVersion, receipt, 120m, null,
            [InstallmentAllocation.Create(installment.Id, 100m).Value], "owner", scenario.Clock.GetUtcNow()).Value;
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExcessReceipt);

        // Act
        var result = await handler.Handle(new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, fresh, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task A_regenerated_instruction_after_the_second_member_left_is_approved_alone()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var account = scenario.AddVerifiedAccount();
        var installment = scenario.Payments.ApproveSchedule();
        var stale = await scenario.GenerateInstruction(account, installment, quoteId: null, ct);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        scenario.Clock.CurrentInstant = PaymentScenario.Now + AfterTheDeactivation;
        var regeneration = new GeneratePaymentInstructionsCommand(scenario.BookingId, stale,
            scenario.GenerateInput(account, [installment.Id], quoteId: null, scenario.DocumentVersion(stale)), "owner", PaymentApplicationInputs.Key());
        var regenerated = await scenario.GenerateHandler().Handle(regeneration, ct);
        var fresh = regenerated.Value;

        // Act
        var result = await scenario.Workflow.Change(fresh, scenario.Change(fresh, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        regenerated.IsSuccess.ShouldBeTrue();
        result.IsSuccess.ShouldBeTrue();
        scenario.Instructions.Audits[^1].ActiveStaffCount.ShouldBe(1);
    }
}
