using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects drafting of financial records and receipts: a draft is stored for approval and never changes what the customer owes or has paid.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class BookingPaymentDraftCommandHandlerTests
{
    [Fact]
    public async Task A_drafted_schedule_is_stored_for_approval_without_creating_an_obligation()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new DraftBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentScheduleDto
        {
            ExpectedVersion = 0,
            Obligation = 100m,
            Installments = [new PaymentInstallmentDto { Amount = 100m, DueDate = PaymentScenario.DueDate }]
        };
        var command = new DraftBookingPaymentScheduleCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var schedule = scenario.Payments.History.ExportState().Schedules.ShouldHaveSingleItem();
        schedule.Id.ShouldBe(result.Value);
        schedule.CreatedBy.ShouldBe("owner");
        scenario.Payments.History.ApprovedSchedule.ShouldBeNull();
        scenario.Payments.Booking.RemainingBalance.ShouldBe(0m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task A_schedule_with_a_non_positive_installment_is_rejected_before_a_history_is_started()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new DraftBookingPaymentScheduleCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentScheduleDto
        {
            ExpectedVersion = 0,
            Obligation = 100m,
            Installments = [new PaymentInstallmentDto { Amount = 0m, DueDate = PaymentScenario.DueDate }]
        };
        var command = new DraftBookingPaymentScheduleCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installment"]);
        scenario.Payments.Booking.FinancialHistory.ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_drafted_quote_is_stored_for_approval_and_is_not_yet_the_agreed_rate()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var handler = new DraftBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentQuoteDto
        {
            SettlementCurrency = "BRL",
            ExpectedVersion = scenario.HistoryVersion,
            Rate = 6m,
            Source = "bank",
            Reference = "quote-1",
            AgreedAt = PaymentScenario.Now,
            ExpiresAt = PaymentScenario.Now.AddDays(1),
            ForRefund = false
        };
        var command = new DraftBookingPaymentQuoteCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var quote = scenario.Payments.History.ExportState().Quotes.ShouldHaveSingleItem();
        quote.Id.ShouldBe(result.Value);
        quote.ForRefund.ShouldBeFalse();
        scenario.Payments.History.ApprovedQuote(result.Value).ShouldBeNull();
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task A_quote_agreed_in_the_future_is_rejected_and_nothing_is_drafted()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        scenario.Payments.ApproveSchedule();
        var handler = new DraftBookingPaymentQuoteCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentQuoteDto
        {
            SettlementCurrency = "BRL",
            ExpectedVersion = scenario.HistoryVersion,
            Rate = 6m,
            Source = "bank",
            Reference = "quote-1",
            AgreedAt = PaymentScenario.Now.AddMinutes(1),
            ExpiresAt = PaymentScenario.Now.AddDays(1),
            ForRefund = false
        };
        var command = new DraftBookingPaymentQuoteCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["quote"]);
        scenario.Payments.History.ExportState().Quotes.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_recorded_receipt_stays_pending_and_pays_nothing_until_it_is_reconciled()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var handler = new RecordBookingReceiptCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Calendar);
        var input = PaymentApplicationInputs.Receipt(scenario.HistoryVersion, 100m, "transfer", PaymentScenario.Now, [PaymentApplicationInputs.Allocation(installment.Id, 100m)]);
        var command = new RecordBookingReceiptCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Payments.History.IsReceiptPending(result.Value).ShouldBeTrue();
        scenario.Payments.History.GetReceiptRefundableCash(result.Value).ShouldBe(100m);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task A_receipt_dated_after_the_business_day_it_is_recorded_on_is_refused()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var handler = new RecordBookingReceiptCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Calendar);
        var input = PaymentApplicationInputs.Receipt(scenario.HistoryVersion, 100m, "transfer", PaymentScenario.Now,
            [PaymentApplicationInputs.Allocation(installment.Id, 100m)]) with
        {
            PaymentDate = scenario.Calendar.Today.AddDays(1)
        };
        var command = new RecordBookingReceiptCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Payments.History.ExportState().Receipts.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(100, 0, 0, PaymentMethodDto.BankTransfer, "allocation")]
    [InlineData(100, 0, 100, (PaymentMethodDto)999, "settlement")]
    [InlineData(100, 101, 100, PaymentMethodDto.BankTransfer, "settlement")]
    public async Task A_receipt_with_an_invalid_allocation_method_or_fee_is_rejected_and_not_recorded(
        decimal gross, decimal fees, decimal allocated, PaymentMethodDto method, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var handler = new RecordBookingReceiptCommandHandler(scenario.BookingOperations, scenario.Clock, scenario.Calendar);
        var input = PaymentApplicationInputs.Receipt(scenario.HistoryVersion, gross, "transfer", PaymentScenario.Now,
            [PaymentApplicationInputs.Allocation(installment.Id, allocated)]) with
        {
            Fees = fees,
            Method = method
        };
        var command = new RecordBookingReceiptCommand(scenario.BookingId, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        scenario.Payments.History.ExportState().Receipts.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_drafted_reconciliation_proposes_the_credit_without_paying_the_installment()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var receipt = scenario.Payments.RecordReceipt(120m, 0m, installment);
        var handler = new DraftBookingReceiptReconciliationCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreateReceiptReconciliationDto
        {
            ExpectedVersion = scenario.HistoryVersion,
            Credit = 120m,
            Allocations = [PaymentApplicationInputs.Allocation(installment.Id, 100m)]
        };
        var command = new DraftBookingReceiptReconciliationCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var reconciliation = scenario.Payments.History.ExportState().Reconciliations.ShouldHaveSingleItem();
        reconciliation.Id.ShouldBe(result.Value);
        reconciliation.ReceiptId.ShouldBe(receipt);
        reconciliation.Credit.ShouldBe(120m);
        scenario.Payments.Booking.AmountPaid.ShouldBe(0m);
        scenario.Payments.Booking.RemainingBalance.ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task A_reconciliation_with_an_invalid_allocation_is_rejected_and_nothing_is_drafted()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var installment = scenario.Payments.ApproveSchedule();
        var receipt = scenario.Payments.RecordReceipt(120m, 0m, installment);
        var handler = new DraftBookingReceiptReconciliationCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreateReceiptReconciliationDto
        {
            ExpectedVersion = scenario.HistoryVersion,
            Credit = 120m,
            Allocations = [PaymentApplicationInputs.Allocation(Guid.Empty, 100m)]
        };
        var command = new DraftBookingReceiptReconciliationCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["allocation"]);
        scenario.Payments.History.ExportState().Reconciliations.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_drafted_refund_is_stored_for_approval_and_the_cash_stays_refundable()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var handler = new DraftBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentRefundDto
        {
            ExpectedVersion = scenario.HistoryVersion,
            ActualSettlement = 50m,
            OriginalCashBasis = 50m,
            CreditReversed = 0m,
            AmountPayable = 50m,
            ReversedAllocations = [],
            Reference = "return",
            PerformedAt = PaymentScenario.Now
        };
        var command = new DraftBookingPaymentRefundCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var refund = scenario.Payments.History.ExportState().Refunds.ShouldHaveSingleItem();
        refund.Id.ShouldBe(result.Value);
        refund.ReceiptId.ShouldBe(receipt);
        scenario.Payments.History.GetReceiptRefundableCash(receipt).ShouldBe(100m);
        scenario.Histories.SavedBookingIds.ShouldBe([scenario.BookingId]);
    }

    [Fact]
    public async Task A_full_refund_is_drafted_against_the_allocation_whose_credit_it_reverses()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = BookingPaymentTestData.PayNetOfFees(scenario, scenario.Payments.ApproveSchedule());
        var allocation = scenario.Payments.History.ExportState().Allocations.ShouldHaveSingleItem();
        var handler = new DraftBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentRefundDto
        {
            ExpectedVersion = scenario.HistoryVersion,
            ActualSettlement = 100m,
            OriginalCashBasis = 100m,
            CreditReversed = 95m,
            AmountPayable = 100m,
            ReversedAllocations = [PaymentApplicationInputs.Allocation(allocation.Id, 95m)],
            Reference = "full refund",
            PerformedAt = PaymentScenario.Now
        };
        var command = new DraftBookingPaymentRefundCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var refund = scenario.Payments.History.ExportState().Refunds.ShouldHaveSingleItem();
        refund.Id.ShouldBe(result.Value);
        refund.CreditReversed.ShouldBe(95m);
        refund.ReversedAllocations.ShouldHaveSingleItem().TargetId.ShouldBe(allocation.Id);
        scenario.Payments.Booking.RemainingBalance.ShouldBe(5m);
    }

    [Fact]
    public async Task A_refund_reversing_an_invalid_allocation_is_rejected_and_nothing_is_drafted()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var receipt = scenario.Payments.RecordReceipt(100m, 0m, scenario.Payments.ApproveSchedule());
        var handler = new DraftBookingPaymentRefundCommandHandler(scenario.BookingOperations, scenario.Clock);
        var input = new CreatePaymentRefundDto
        {
            ExpectedVersion = scenario.HistoryVersion,
            ActualSettlement = 50m,
            OriginalCashBasis = 50m,
            CreditReversed = 50m,
            AmountPayable = 50m,
            ReversedAllocations = [PaymentApplicationInputs.Allocation(Guid.CreateVersion7(), 0m)],
            Reference = "return",
            PerformedAt = PaymentScenario.Now
        };
        var command = new DraftBookingPaymentRefundCommand(scenario.BookingId, receipt, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["allocation"]);
        scenario.Payments.History.ExportState().Refunds.ShouldBeEmpty();
        scenario.Histories.SavedBookingIds.ShouldBeEmpty();
    }
}
