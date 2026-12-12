using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects approval of drafted schedules, quotes and refunds: a defined confirmed reason, the staffing rule, and a staged history.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class BookingPaymentApprovalCommandHandlerTests
{
    [Fact]
    public async Task A_sole_admin_approves_their_own_schedule_and_the_obligation_becomes_due()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario.Payments);
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.InitialObligation);
        var command = new ApproveBookingPaymentScheduleCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var approved = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull();
        approved.Id.ShouldBe(schedule);
        approved.SelfApproved.ShouldBeTrue();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task With_two_active_staff_the_creator_cannot_approve_their_own_schedule()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario.Payments);
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.InitialObligation);
        var command = new ApproveBookingPaymentScheduleCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Payments.History.ApprovedSchedule.ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_schedule_approval_with_an_undefined_reason_is_rejected_before_the_booking_is_loaded()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario.Payments);
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, PaymentApplicationInputs.UndefinedReason);
        var command = new ApproveBookingPaymentScheduleCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["reason"]);
        scenario.Payments.History.ApprovedSchedule.ShouldBeNull();
        scenario.Clock.ReadCount.ShouldBe(0);
    }

    [Fact]
    public async Task An_unconfirmed_schedule_approval_leaves_the_schedule_a_draft()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario.Payments);
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.InitialObligation, confirmed: false);
        var command = new ApproveBookingPaymentScheduleCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["approval"]);
        scenario.Payments.History.ApprovedSchedule.ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_financial_command_for_an_unknown_booking_is_not_found_and_stages_nothing()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new ApproveBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(0, FinancialReasonDto.InitialObligation);
        var command = new ApproveBookingPaymentScheduleCommand(Guid.CreateVersion7(), Guid.CreateVersion7(), input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
        scenario.IdempotencyStore.CompletedCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_sole_admin_approves_a_drafted_quote_and_it_becomes_the_agreed_rate()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var quote = StaffingAwareReviewTestData.DraftQuote(scenario.Payments);
        var handler = new ApproveBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.QuoteAgreed);
        var command = new ApproveBookingPaymentQuoteCommand(scenario.BookingId, quote, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var approved = scenario.Payments.History.ApprovedQuote(quote).ShouldNotBeNull();
        approved.BrlPerEuro.ShouldBe(6m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, "reason")]
    [InlineData(FinancialReasonDto.QuoteAgreed, false, "approval")]
    public async Task A_quote_approval_without_a_defined_confirmed_reason_leaves_the_quote_unapproved(FinancialReasonDto reason, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var quote = StaffingAwareReviewTestData.DraftQuote(scenario.Payments);
        var handler = new ApproveBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new ApproveBookingPaymentQuoteCommand(scenario.BookingId, quote, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.History.ApprovedQuote(quote).ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sole_admin_approves_a_drafted_refund_and_the_returned_cash_is_no_longer_refundable()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.DraftRefund(scenario, receipt);
        var handler = new ApproveBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.RefundPerformed);
        var command = new ApproveBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(50m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, "reason")]
    [InlineData(FinancialReasonDto.RefundPerformed, false, "approval")]
    public async Task A_refund_approval_without_a_defined_confirmed_reason_keeps_the_cash_refundable(FinancialReasonDto reason, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.DraftRefund(scenario, receipt);
        var handler = new ApproveBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Staffing);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new ApproveBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
