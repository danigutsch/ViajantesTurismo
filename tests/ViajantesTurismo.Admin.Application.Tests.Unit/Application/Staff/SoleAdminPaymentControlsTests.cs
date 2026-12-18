using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;

/// <summary>One person with only the Admin role completes every payment two-person control alone, however the directory got there.</summary>
public sealed class SoleAdminPaymentControlsTests
{
    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_drafts_and_approves_a_payment_schedule_alone_and_the_approval_records_one_active_member(SoleAdminDirectoryState state)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(SoleAdminDirectoryTestData.ForPayments(state));
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario.Payments);
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.InitialObligation);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentScheduleCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var approved = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull();
        approved.SelfApproved.ShouldBeTrue();
        approved.Approval.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_drafts_and_approves_a_quote_alone(SoleAdminDirectoryState state)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(SoleAdminDirectoryTestData.ForPayments(state));
        scenario.Payments.ApproveSchedule();
        var quote = StaffingAwareReviewTestData.DraftQuote(scenario.Payments);
        var handler = new ApproveBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.QuoteAgreed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentQuoteCommand(scenario.BookingId, quote, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.ApprovedQuote(quote).ShouldNotBeNull();
    }

    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_drafts_and_approves_a_receipt_reconciliation_alone(SoleAdminDirectoryState state)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(SoleAdminDirectoryTestData.ForPayments(state));
        var reconciliation = BookingPaymentTestData.DraftExcessReconciliation(scenario, scenario.Payments.ApproveSchedule());
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExcessReceipt);

        // Act
        var result = await handler.Handle(new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_drafts_and_approves_a_refund_alone(SoleAdminDirectoryState state)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(SoleAdminDirectoryTestData.ForPayments(state));
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.DraftRefund(scenario, receipt);
        var handler = new ApproveBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.RefundPerformed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(50m);
    }

    [Theory]
    [InlineData(SoleAdminDirectoryState.NotRegistered)]
    [InlineData(SoleAdminDirectoryState.InitialMemberOnly)]
    [InlineData(SoleAdminDirectoryState.SecondMemberDeactivated)]
    [InlineData(SoleAdminDirectoryState.OperatorAndReaderRegistered)]
    public async Task A_sole_admin_creates_verifies_and_approves_an_account_and_an_instruction_alone(SoleAdminDirectoryState state)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario(SoleAdminDirectoryTestData.ForPayments(state));
        var account = scenario.AddDraftAccount();
        var verify = new VerifyPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock, scenario.Staffing);
        var verification = new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Method = PaymentAccountVerificationMethodDto.BankStatement,
            CheckedAt = PaymentScenario.Now,
            IndependentCheckAttested = true,
            Confirmed = true
        };

        // Act
        var verified = await verify.Handle(new VerifyPaymentAccountCommand(account.Id, verification, "owner", PaymentApplicationInputs.Key()), ct);
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        var approved = await scenario.Workflow.Change(documentId, scenario.Change(documentId, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        verified.IsSuccess.ShouldBeTrue();
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
        approved.IsSuccess.ShouldBeTrue();
        var audit = scenario.Instructions.Audits[^1];
        audit.SelfApproved.ShouldBeTrue();
        audit.ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task A_quote_drafted_while_two_members_were_active_is_approved_alone_once_one_member_is_left()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        scenario.Payments.ApproveSchedule();
        var quote = StaffingAwareReviewTestData.DraftQuote(scenario.Payments);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        var handler = new ApproveBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.QuoteAgreed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentQuoteCommand(scenario.BookingId, quote, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.ApprovedQuote(quote).ShouldNotBeNull();
    }

    [Fact]
    public async Task A_refund_drafted_while_two_members_were_active_is_approved_alone_once_one_member_is_left()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.DraftRefund(scenario, receipt);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        var handler = new ApproveBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.RefundPerformed);

        // Act
        var result = await handler.Handle(new ApproveBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(50m);
    }

    [Fact]
    public async Task A_reconciliation_drafted_while_two_members_were_active_is_approved_alone_once_one_member_is_left()
    {
        // Arrange
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var reconciliation = BookingPaymentTestData.DraftExcessReconciliation(scenario, scenario.Payments.ApproveSchedule());
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));
        var handler = new ApproveBookingReceiptReconciliationCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Instructions, scenario.Calendar, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ExcessReceipt);

        // Act
        var result = await handler.Handle(new ApproveBookingReceiptReconciliationCommand(scenario.BookingId, reconciliation, input, "owner", PaymentApplicationInputs.Key()), TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task An_instruction_generated_while_two_members_were_active_is_approved_alone_once_one_member_is_left()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var staff = PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1));
        var scenario = new PaymentApplicationScenario(staff);
        var documentId = await scenario.GenerateEuroInstruction(ct);
        PendingApprovalStaffingTestData.DeactivateOthers(staff, "owner", PaymentScenario.Now.AddHours(1));

        // Act
        var result = await scenario.Workflow.Change(documentId, scenario.Change(documentId, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Instructions.Audits[^1].ActiveStaffCount.ShouldBe(1);
    }
}
