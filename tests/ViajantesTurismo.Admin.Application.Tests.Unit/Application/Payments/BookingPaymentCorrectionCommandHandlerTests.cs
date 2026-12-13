using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects corrections of recorded financial facts: refund corrections, receipt reversals, approval withdrawals and independent reviews.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class BookingPaymentCorrectionCommandHandlerTests
{
    [Fact]
    public async Task Correcting_an_approved_refund_makes_the_cash_refundable_again_and_keeps_the_refund_on_record()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.ApproveRefund(scenario, receipt);
        var handler = new CorrectBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.RefundRecordError);
        var command = new CorrectBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var state = scenario.Payments.History.ExportState();
        state.RefundCorrections.ShouldHaveSingleItem();
        state.Refunds.ShouldHaveSingleItem().Id.ShouldBe(refund);
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.RefundRecordError, false, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.RefundPerformed, true, ResultStatus.Conflict)]
    public async Task A_refund_correction_needs_the_confirmed_record_error_reason(FinancialReasonDto reason, bool confirmed, ResultStatus expected)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var refund = BookingPaymentTestData.ApproveRefund(scenario, receipt);
        var handler = new CorrectBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new CorrectBookingPaymentRefundCommand(scenario.BookingId, refund, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expected);
        scenario.Payments.History.ExportState().RefundCorrections.ShouldBeEmpty();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(50m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Reversing_a_receipt_recorded_in_error_leaves_no_refundable_cash_and_keeps_the_receipt_on_record()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var handler = new ReverseBookingReceiptCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ReceiptError);
        var command = new ReverseBookingReceiptCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(0m);
        scenario.Payments.History.ExportState().Receipts.ShouldHaveSingleItem().Id.ShouldBe(receipt);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.ReceiptError, false, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.RefundPerformed, true, ResultStatus.Conflict)]
    public async Task A_receipt_reversal_needs_the_confirmed_receipt_error_reason(FinancialReasonDto reason, bool confirmed, ResultStatus expected)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var handler = new ReverseBookingReceiptCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new ReverseBookingReceiptCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expected);
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Withdrawing_the_approval_of_the_current_schedule_stops_new_instructions_for_the_booking()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var schedule = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull().Id;
        var handler = new WithdrawBookingFinancialApprovalCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, FinancialReasonDto.ApprovalWithdrawn);
        var command = new WithdrawBookingFinancialApprovalCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.ExportState().Withdrawals.ShouldHaveSingleItem().TargetId.ShouldBe(schedule);
        scenario.Payments.History.CanInstruct(scenario.Payments.Booking.TotalPrice, scenario.Payments.Booking.Status).ShouldBeFalse();
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Theory]
    [InlineData(PaymentApplicationInputs.UndefinedReason, true, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.ApprovalWithdrawn, false, ResultStatus.Invalid)]
    [InlineData(FinancialReasonDto.TermsChanged, true, ResultStatus.Conflict)]
    public async Task An_approval_withdrawal_needs_its_own_confirmed_reason(FinancialReasonDto reason, bool confirmed, ResultStatus expected)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var schedule = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull().Id;
        var handler = new WithdrawBookingFinancialApprovalCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = PaymentApplicationInputs.Approval(scenario.HistoryVersion, reason, confirmed);
        var command = new WithdrawBookingFinancialApprovalCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expected);
        scenario.Payments.History.ExportState().Withdrawals.ShouldBeEmpty();
        scenario.Payments.History.CanInstruct(scenario.Payments.Booking.TotalPrice, scenario.Payments.Booking.Status).ShouldBeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Another_person_records_a_review_of_the_schedule_without_revoking_its_approval(bool changesRequested)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var schedule = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull().Id;
        var handler = new ReviewBookingFinancialRecordCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new ReviewFinancialRecordDto { ExpectedVersion = scenario.HistoryVersion, ChangesRequested = changesRequested };
        var command = new ReviewBookingFinancialRecordCommand(scenario.BookingId, schedule, input, "reviewer", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var review = scenario.Payments.History.ExportState().Reviews.ShouldHaveSingleItem();
        review.TargetId.ShouldBe(schedule);
        review.ReviewerId.ShouldBe("reviewer");
        review.ChangesRequested.ShouldBe(changesRequested);
        scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull().Id.ShouldBe(schedule);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task The_creator_cannot_review_their_own_schedule()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var schedule = scenario.Payments.History.ApprovedSchedule.ShouldNotBeNull().Id;
        var handler = new ReviewBookingFinancialRecordCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new ReviewFinancialRecordDto { ExpectedVersion = scenario.HistoryVersion, ChangesRequested = false };
        var command = new ReviewBookingFinancialRecordCommand(scenario.BookingId, schedule, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Payments.History.ExportState().Reviews.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
