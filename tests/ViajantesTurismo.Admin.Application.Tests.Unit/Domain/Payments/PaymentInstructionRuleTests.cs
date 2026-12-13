using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the rules for freezing payment instructions, delivering them and matching exact receipts against them.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionRuleTests
{
    [Fact]
    public void A_euro_instruction_freezes_the_outstanding_installments_against_the_verified_account_revision()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var account = FinancialHistoryTestData.VerifiedEuroAccount();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installments[0].Id, installments[1].Id], null, "reference", PaymentScenario.Now);

        // Assert
        var instruction = result.Value;
        instruction.BookingId.ShouldBe(scenario.Booking.Id);
        instruction.ScheduleId.ShouldBe(scenario.History.ApprovedSchedule.ShouldNotBeNull().Id);
        instruction.AccountId.ShouldBe(account.Id);
        instruction.AccountRevisionId.ShouldBe(account.Current.Id);
        instruction.SettlementCurrency.ShouldBe(Currency.Eur);
        instruction.ObligationAmount.ShouldBe(100m);
        instruction.SettlementAmount.ShouldBe(100m);
        instruction.Reference.ShouldBe("reference");
        instruction.Quote.ShouldBeNull();
        instruction.QuoteExpiresAt.ShouldBeNull();
        instruction.Installments.Count.ShouldBe(2);
        var second = instruction.Installments[1];
        second.InstallmentId.ShouldBe(installments[1].Id);
        second.DueDate.ShouldBe(installments[1].DueDate);
        second.ObligationAmount.ShouldBe(40m);
        second.SettlementAmount.ShouldBe(40m);
        second.RoundingAdjustment.ShouldBe(0m);
    }

    [Fact]
    public void A_real_instruction_freezes_the_agreed_quote_and_its_expiry()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5.5m, false);
        var account = FinancialHistoryTestData.VerifiedPixAccount();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], quote, "reference", PaymentScenario.Now);

        // Assert
        var instruction = result.Value;
        instruction.SettlementCurrency.ShouldBe(Currency.Brl);
        instruction.ObligationAmount.ShouldBe(100m);
        instruction.SettlementAmount.ShouldBe(550m);
        instruction.Quote.ShouldNotBeNull().Rate.ShouldBe(5.5m);
        instruction.QuoteExpiresAt.ShouldBe(PaymentScenario.Now.AddHours(1));
        FrozenPaymentInstruction.Restore(instruction.ExportState()).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Restored_instruction_installments_equal_the_frozen_ones()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "reference", PaymentScenario.Now).Value;

        // Act
        var restored = FrozenPaymentInstruction.Restore(instruction.ExportState());

        // Assert
        restored.Value.Installments.ShouldHaveSingleItem().ShouldBe(instruction.Installments.ShouldHaveSingleItem());
        restored.Value.SettlementAmount.ShouldBe(instruction.SettlementAmount);
    }

    [Theory]
    [InlineData("missing-clock")]
    [InlineData("local-clock")]
    [InlineData("clock-before-the-last-financial-change")]
    [InlineData("no-installments")]
    [InlineData("duplicate-installments")]
    [InlineData("blank-reference")]
    [InlineData("overlong-reference")]
    [InlineData("control-character-reference")]
    [InlineData("quote-on-a-euro-account")]
    public void An_instruction_needs_a_current_UTC_clock_distinct_installments_a_clean_reference_and_no_quote_for_euro(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var now = invalid switch
        {
            "missing-clock" => default,
            "local-clock" => PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)),
            "clock-before-the-last-financial-change" => PaymentScenario.Now.AddSeconds(-1),
            _ => PaymentScenario.Now
        };
        IReadOnlyList<Guid> selected = invalid switch
        {
            "no-installments" => [],
            "duplicate-installments" => [installment.Id, installment.Id],
            _ => [installment.Id]
        };
        var reference = invalid switch
        {
            "blank-reference" => " ",
            "overlong-reference" => new string('r', 129),
            "control-character-reference" => "reference\n",
            _ => "reference"
        };
        Guid? selectedQuote = invalid == "quote-on-a-euro-account" ? quote : null;

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, selected, selectedQuote, reference, now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Theory]
    [InlineData("draft-account")]
    [InlineData("retired-account")]
    [InlineData("cancelled-booking")]
    public void An_instruction_is_generated_only_for_a_verified_active_account_and_a_live_booking(string blocked)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = blocked == "draft-account"
            ? StaffingAwareReviewTestData.DraftAccount()
            : FinancialHistoryTestData.VerifiedEuroAccount();
        Result prerequisite = blocked switch
        {
            "retired-account" => account.Retire(account.Version, "owner", now, PaymentAccountReason.NoLongerUsed, true),
            "cancelled-booking" => scenario.Tour.CancelBooking(scenario.Booking.Id),
            _ => Result.Ok()
        };
        prerequisite.IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void An_instruction_cannot_be_generated_after_the_approval_of_the_terms_was_withdrawn()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, scenario.History.ExportState().Schedules[0].Id,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void An_instruction_cannot_select_unknown_or_fully_paid_installments()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var receipt = scenario.RecordReceipt(60m, 0m, installments[0]);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 60m, null, FinancialHistoryTestData.Select(installments[0].Id, 60m));
        var account = FinancialHistoryTestData.VerifiedEuroAccount();

        // Act
        var paid = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installments[0].Id], null, "reference", PaymentScenario.Now);
        var unknown = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [Guid.CreateVersion7()], null, "reference", PaymentScenario.Now);
        var open = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installments[1].Id], null, "reference", PaymentScenario.Now);

        // Assert
        paid.Status.ShouldBe(ResultStatus.Invalid);
        paid.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installments"]);
        unknown.Status.ShouldBe(ResultStatus.Invalid);
        unknown.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installments"]);
        open.Value.ObligationAmount.ShouldBe(40m);
    }

    [Theory]
    [InlineData("no-quote")]
    [InlineData("unknown-quote")]
    [InlineData("draft-quote")]
    [InlineData("refund-quote")]
    [InlineData("withdrawn-quote")]
    [InlineData("expired-quote")]
    public void A_real_instruction_needs_an_approved_unexpired_payment_quote(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var draftQuote = FinancialHistoryTestData.DraftQuote(scenario, 5m, false);
        var refundQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, true);
        var withdrawnQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, withdrawnQuote,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();
        var expiredQuote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false, now.AddHours(-2), now);
        Guid? quote = invalid switch
        {
            "no-quote" => null,
            "unknown-quote" => Guid.CreateVersion7(),
            "draft-quote" => draftQuote,
            "refund-quote" => refundQuote,
            "withdrawn-quote" => withdrawnQuote,
            _ => expiredQuote
        };
        var account = FinancialHistoryTestData.VerifiedPixAccount();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], quote, "reference", now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Theory]
    [InlineData("0.01", "0.001")]
    [InlineData("79228162514264337593543950335", "2")]
    public void A_real_instruction_whose_settlement_rounds_to_nothing_or_cannot_be_represented_is_rejected(string obligationText, string rateText)
    {
        // Arrange
        var obligation = decimal.Parse(obligationText, System.Globalization.CultureInfo.InvariantCulture);
        var rate = decimal.Parse(rateText, System.Globalization.CultureInfo.InvariantCulture);
        var scenario = new PaymentScenario();
        var installment = FinancialHistoryTestData.ApproveSchedule(scenario, obligation).ShouldHaveSingleItem();
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, rate, false);
        var account = FinancialHistoryTestData.VerifiedPixAccount();

        // Act
        var result = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], quote, "reference", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["settlement"]);
    }

    [Theory]
    [InlineData("another-account")]
    [InlineData("local-clock")]
    public void A_frozen_instruction_is_delivered_only_for_its_own_account_at_a_UTC_instant(string change)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now).Value;
        var presented = change == "another-account" ? FinancialHistoryTestData.VerifiedEuroAccount() : account;
        var clock = change == "local-clock" ? now.ToOffset(TimeSpan.FromHours(1)) : now;

        // Act
        var deliverable = scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, presented, clock);

        // Assert
        deliverable.ShouldBeFalse();
        scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, account, now).ShouldBeTrue();
    }

    [Fact]
    public void A_frozen_instruction_is_not_delivered_after_its_account_was_revised_even_when_verified_again()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now).Value;
        account.Revise(account.Version, "EUR", account.Current.Recipient, "owner", now).IsSuccess.ShouldBeTrue();
        account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var deliverable = scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, account, now);

        // Assert
        deliverable.ShouldBeFalse();
    }

    [Fact]
    public void A_frozen_instruction_is_not_delivered_after_a_payment_changed_the_balance_it_froze()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now).Value;
        var receipt = scenario.RecordReceipt(10m, 0m, installment);
        FinancialHistoryTestData.Reconcile(scenario, receipt, 10m, null, FinancialHistoryTestData.Select(installment.Id, 10m));

        // Act
        var deliverable = scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, account, now);

        // Assert
        deliverable.ShouldBeFalse();
    }

    [Fact]
    public void A_frozen_instruction_is_not_delivered_after_its_terms_were_replaced()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var account = FinancialHistoryTestData.VerifiedEuroAccount();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, account, [installment.Id], null, "reference", now).Value;
        var replacement = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, 100m,
            [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", now).Value;
        scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, replacement,
            FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var deliverable = scenario.Tour.CanDeliverBookingPaymentInstruction(instruction, account, now);

        // Assert
        deliverable.ShouldBeFalse();
    }

    [Fact]
    public void An_exact_receipt_matching_the_frozen_instruction_settles_its_installment()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "reference", now).Value;
        var instructionId = Guid.CreateVersion7();
        var receipt = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, scenario.History.Version, ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value,
            FinancialHistoryTestData.BusinessDate, now, PaymentMethod.BankTransfer, "reference", [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", now, FinancialHistoryTestData.BusinessDate).Value;
        var reconciliation = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, null,
            [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", now, instructionId).Value;
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, reconciliation,
            FinancialHistoryTestData.Approval(FinancialReason.ExactReceipt), TestStaffing.SoleAdmin, instruction, PaymentScenario.DueDate);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Booking.RemainingBalance.ShouldBe(0m);
        scenario.History.GetReconciliationInstructionId(reconciliation).ShouldBe(instructionId);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("ReconciliationApproved");
        recorded.Reason.ShouldBe(FinancialReason.ExactReceipt);
    }

    [Theory]
    [InlineData("no-instruction-pinned")]
    [InlineData("frozen-terms-not-supplied")]
    [InlineData("settlement-business-date-not-supplied")]
    [InlineData("settled-after-the-due-date")]
    [InlineData("different-reference")]
    [InlineData("fees-deducted")]
    [InlineData("settlement-not-evidenced")]
    [InlineData("partial-credit")]
    [InlineData("no-allocations")]
    public void A_receipt_is_exact_only_when_it_matches_the_pinned_frozen_instruction_in_full_and_on_time(string mismatch)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "reference", now).Value;
        var settlement = ReceiptSettlement.Create(Currency.Eur, 100m, mismatch == "fees-deducted" ? 1m : 0m).Value;
        DateTimeOffset? settledAt = mismatch == "settlement-not-evidenced" ? null : now;
        var reference = mismatch == "different-reference" ? "another" : "reference";
        var receipt = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, scenario.History.Version, settlement, FinancialHistoryTestData.BusinessDate, settledAt,
            PaymentMethod.BankTransfer, reference, [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", now, FinancialHistoryTestData.BusinessDate).Value;
        var credit = mismatch == "partial-credit" ? 90m : 100m;
        IReadOnlyList<InstallmentAllocation> allocations = mismatch == "no-allocations" ? [] : [FinancialHistoryTestData.Select(installment.Id, credit)];
        Guid? pinned = mismatch == "no-instruction-pinned" ? null : Guid.CreateVersion7();
        var reconciliation = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, credit, null, allocations, "owner", now, pinned).Value;
        var frozenTerms = mismatch == "frozen-terms-not-supplied" ? null : instruction;
        DateOnly? businessDate = mismatch switch
        {
            "settlement-business-date-not-supplied" => null,
            "settled-after-the-due-date" => PaymentScenario.DueDate.AddDays(1),
            _ => FinancialHistoryTestData.BusinessDate
        };
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, version, reconciliation,
            FinancialHistoryTestData.Approval(FinancialReason.ExactReceipt), TestStaffing.SoleAdmin, frozenTerms, businessDate);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.IsReceiptPending(receipt).ShouldBeTrue();
        scenario.Booking.AmountPaid.ShouldBe(0m);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void A_real_receipt_settled_at_the_expiry_of_the_frozen_quote_is_not_exact()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var now = PaymentScenario.Now;
        var expiry = now.AddHours(1);
        var quote = FinancialHistoryTestData.ApproveQuote(scenario, 5m, false);
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedPixAccount(), [installment.Id], quote, "reference", now).Value;
        var settlement = ReceiptSettlement.Create(Currency.Brl, 500m, 0m).Value;
        var receipt = scenario.Tour.RecordBookingReceipt(scenario.Booking.Id, scenario.History.Version, settlement, FinancialHistoryTestData.BusinessDate, expiry,
            PaymentMethod.BankTransfer, "reference", [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", expiry, FinancialHistoryTestData.BusinessDate).Value;
        var reconciliation = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 100m, quote,
            [FinancialHistoryTestData.Select(installment.Id, 100m)], "owner", expiry, Guid.CreateVersion7()).Value;
        var approval = FinancialApproval.Create("owner", expiry, FinancialReason.ExactReceipt, true).Value;

        // Act
        var result = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, reconciliation,
            approval, TestStaffing.SoleAdmin, instruction, FinancialHistoryTestData.BusinessDate);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        instruction.SettlementAmount.ShouldBe(500m);
        scenario.History.IsReceiptPending(receipt).ShouldBeTrue();
    }

    [Fact]
    public void Frozen_terms_report_timely_settlement_only_up_to_the_earliest_due_date()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installments = FinancialHistoryTestData.ApproveSchedule(scenario, 60m, 40m);
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(),
            [installments[0].Id, installments[1].Id], null, "reference", PaymentScenario.Now).Value;

        // Act
        var onFirstDueDate = instruction.IsTimelySettlement(PaymentScenario.DueDate);
        var onSecondDueDate = instruction.IsTimelySettlement(PaymentScenario.DueDate.AddDays(1));
        var withoutDate = instruction.IsTimelySettlement(default);

        // Assert
        onFirstDueDate.ShouldBeTrue();
        onSecondDueDate.ShouldBeFalse();
        withoutDate.ShouldBeFalse();
    }
}
