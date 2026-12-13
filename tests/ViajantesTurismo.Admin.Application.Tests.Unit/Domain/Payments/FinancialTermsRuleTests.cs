using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the rules for drafting, approving, reviewing and withdrawing payment terms and agreed quotes.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialTermsRuleTests
{
    [Fact]
    public void Terms_whose_installments_do_not_add_up_to_the_obligation_are_rejected_without_starting_a_history()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = PaymentInstallment.Create(60m, PaymentScenario.DueDate).Value;

        // Act
        var result = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m, [installment], "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installments"]);
        scenario.Booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Theory]
    [InlineData("blank-actor")]
    [InlineData("control-character-actor")]
    [InlineData("missing-clock")]
    [InlineData("local-clock")]
    [InlineData("clock-before-last-change")]
    public void A_financial_change_needs_an_identified_actor_and_a_UTC_instant_not_before_the_last_change(string invalid)
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var version = scenario.History.Version;
        var actor = invalid switch
        {
            "blank-actor" => " ",
            "control-character-actor" => "owner\n",
            _ => "owner"
        };
        var now = invalid switch
        {
            "missing-clock" => default,
            "local-clock" => PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)),
            "clock-before-last-change" => PaymentScenario.Now.AddSeconds(-1),
            _ => PaymentScenario.Now
        };
        var replacement = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;

        // Act
        var result = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, version, 100m, [replacement], actor, now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["action"]);
        scenario.History.Version.ShouldBe(version);
        scenario.History.ExportState().Schedules.ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("draft-schedule")]
    [InlineData("approve-schedule")]
    [InlineData("draft-quote")]
    [InlineData("approve-quote")]
    [InlineData("review")]
    [InlineData("withdraw-approval")]
    [InlineData("record-receipt")]
    [InlineData("draft-reconciliation")]
    [InlineData("approve-reconciliation")]
    [InlineData("allocate")]
    [InlineData("release-allocations")]
    [InlineData("reverse-receipt")]
    [InlineData("draft-refund")]
    [InlineData("approve-refund")]
    [InlineData("correct-refund")]
    public void Every_financial_command_conflicts_when_it_was_prepared_against_a_stale_revision(string command)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var tour = scenario.Tour;
        var booking = scenario.Booking.Id;
        var now = PaymentScenario.Now;
        var current = scenario.History.Version;
        var stale = current - 1;
        var target = scenario.History.ExportState().Schedules[0].Id;
        var selection = FinancialHistoryTestData.Select(installment.Id, 100m);
        var settlement = ReceiptSettlement.Create(Currency.Eur, 100m, 0m).Value;
        var quote = AgreedFxQuote.Create(Currency.Brl, 5m, "bank", "agreement", now, now.AddHours(1), now).Value;

        // Act
        var result = command switch
        {
            "draft-schedule" => tour.DraftBookingPaymentSchedule(booking, stale, 100m, [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", now),
            "approve-schedule" => tour.ApproveBookingPaymentSchedule(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin),
            "draft-quote" => tour.DraftBookingPaymentQuote(booking, stale, quote, false, "owner", now),
            "approve-quote" => tour.ApproveBookingPaymentQuote(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.QuoteAgreed), TestStaffing.SoleAdmin),
            "review" => tour.ReviewBookingFinancialRecord(booking, stale, target, false, "reviewer", now),
            "withdraw-approval" => tour.WithdrawBookingFinancialApproval(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)),
            "record-receipt" => tour.RecordBookingReceipt(booking, stale, settlement, FinancialHistoryTestData.BusinessDate, now, PaymentMethod.BankTransfer, "receipt", [selection], "owner", now, FinancialHistoryTestData.BusinessDate),
            "draft-reconciliation" => tour.DraftBookingReceiptReconciliation(booking, stale, target, 100m, null, [selection], "owner", now),
            "approve-reconciliation" => tour.ApproveBookingReceiptReconciliation(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.MismatchedReceipt), TestStaffing.SoleAdmin),
            "allocate" => tour.AllocateBookingPayment(booking, stale, target, [selection], FinancialHistoryTestData.Approval(FinancialReason.AllocationSelected)),
            "release-allocations" => tour.ReleaseBookingPaymentAllocations(booking, stale, [selection], FinancialHistoryTestData.Approval(FinancialReason.AllocationSelected)),
            "reverse-receipt" => tour.ReverseBookingReceipt(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.ReceiptError)),
            "draft-refund" => tour.DraftBookingPaymentRefund(booking, stale, target, 10m, 0m, 10m, null, [], "refund", now, "owner", now),
            "approve-refund" => tour.ApproveBookingPaymentRefund(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.RefundPerformed), TestStaffing.SoleAdmin),
            "correct-refund" => tour.CorrectBookingPaymentRefund(booking, stale, target, FinancialHistoryTestData.Approval(FinancialReason.RefundRecordError)),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(current);
    }

    [Theory]
    [InlineData("superseded-terms")]
    [InlineData("another-schedule")]
    [InlineData("amendment-as-first-terms")]
    public void Replacement_terms_are_approved_only_as_the_latest_draft_and_as_an_amendment(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var approved = scenario.History.ExportState().Schedules[0].Id;
        var draft = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, 80m,
            [PaymentInstallment.Create(80m, PaymentScenario.DueDate).Value], "owner", PaymentScenario.Now).Value;
        var target = rejected switch
        {
            "superseded-terms" => approved,
            "another-schedule" => Guid.CreateVersion7(),
            _ => draft
        };
        var reason = rejected == "amendment-as-first-terms" ? FinancialReason.InitialObligation : FinancialReason.TermsChanged;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(version);
        scenario.History.ApprovedSchedule.ShouldNotBeNull().Id.ShouldBe(approved);
        scenario.Booking.RemainingBalance.ShouldBe(100m);
    }

    [Fact]
    public void Approved_terms_cannot_be_approved_again_without_a_new_draft()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var approved = scenario.History.ExportState().Schedules[0].Id;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, version, approved,
            FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void First_terms_cannot_be_approved_as_an_amendment()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var draft = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m,
            [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", PaymentScenario.Now).Value;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, draft,
            FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ApprovedSchedule.ShouldBeNull();
        scenario.Booking.RemainingBalance.ShouldBe(0m);
    }

    [Fact]
    public void Terms_of_a_cancelled_booking_are_approved_only_as_a_cancellation_adjustment()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        scenario.Tour.CancelBooking(scenario.Booking.Id).IsSuccess.ShouldBeTrue();
        var draft = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, 0m, [], "owner", PaymentScenario.Now).Value;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, draft,
            FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Booking.RemainingBalance.ShouldBe(100m);
    }

    [Fact]
    public void Draft_terms_cannot_be_approved_after_the_booking_price_changed()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var draft = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m,
            [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", PaymentScenario.Now).Value;
        scenario.Tour.UpdateBookingDiscount(scenario.Booking.Id, DiscountType.Absolute, 10m, "Loyalty discount").IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, draft,
            FinancialHistoryTestData.Approval(FinancialReason.InitialObligation), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Booking.TotalPrice.ShouldBe(90m);
        scenario.History.ApprovedSchedule.ShouldBeNull();
    }

    [Fact]
    public void Approving_the_latest_draft_leaves_an_abandoned_earlier_draft_unapproved()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var now = PaymentScenario.Now;
        var abandoned = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m, [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", now).Value;
        var latest = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, 80m, [PaymentInstallment.Create(80m, PaymentScenario.DueDate).Value], "owner", now).Value;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, latest,
            FinancialHistoryTestData.Approval(FinancialReason.InitialObligation), TestStaffing.SoleAdmin);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.ApprovedSchedule.ShouldNotBeNull().Id.ShouldBe(latest);
        var earlier = scenario.History.ExportState().Schedules.ShouldHaveSingleItem(item => item.Id == abandoned);
        earlier.Approval.ShouldBeNull();
        earlier.Superseded.ShouldBeFalse();
        scenario.Booking.RemainingBalance.ShouldBe(80m);
    }

    [Fact]
    public void A_quote_agreed_after_the_recording_instant_cannot_be_drafted()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var later = PaymentScenario.Now.AddHours(1);
        var terms = AgreedFxQuote.Create(Currency.Brl, 5m, "bank", "agreement", later, later.AddHours(1), later).Value;

        // Act
        var result = scenario.Tour.DraftBookingPaymentQuote(scenario.Booking.Id, 0, terms, false, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["agreementTime"]);
        scenario.Booking.HasFinancialHistory.ShouldBeFalse();
    }

    [Theory]
    [InlineData("unknown-quote")]
    [InlineData("already-approved")]
    [InlineData("reason-is-not-quote-agreed")]
    public void A_quote_is_approved_once_and_only_as_an_agreed_quote(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var quote = rejected == "already-approved"
            ? FinancialHistoryTestData.ApproveQuote(scenario, 5m, false)
            : FinancialHistoryTestData.DraftQuote(scenario, 5m, false);
        var target = rejected == "unknown-quote" ? Guid.CreateVersion7() : quote;
        var reason = rejected == "reason-is-not-quote-agreed" ? FinancialReason.TermsChanged : FinancialReason.QuoteAgreed;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ApproveBookingPaymentQuote(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason), TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(version);
        scenario.History.ApprovedQuote(target).ShouldBe(rejected == "already-approved" ? scenario.History.ApprovedQuote(quote) : null);
    }

    [Fact]
    public void A_quote_counts_as_approved_only_between_its_approval_and_its_withdrawal()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var quote = FinancialHistoryTestData.DraftQuote(scenario, 5.25m, false);

        // Act
        var drafted = scenario.History.ApprovedQuote(quote);
        scenario.Tour.ApproveBookingPaymentQuote(scenario.Booking.Id, scenario.History.Version, quote,
            FinancialHistoryTestData.Approval(FinancialReason.QuoteAgreed), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var approved = scenario.History.ApprovedQuote(quote);
        var withdrawal = scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, quote,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn));
        var withdrawn = scenario.History.ApprovedQuote(quote);

        // Assert
        drafted.ShouldBeNull();
        approved.ShouldNotBeNull().Rate.ShouldBe(5.25m);
        withdrawal.IsSuccess.ShouldBeTrue();
        withdrawn.ShouldBeNull();
        scenario.History.IsApprovalWithdrawn(quote).ShouldBeTrue();
        scenario.History.ApprovedQuote(Guid.CreateVersion7()).ShouldBeNull();
    }

    [Fact]
    public void Withdrawing_the_approval_of_current_terms_blocks_new_instructions_and_keeps_the_obligation_on_record()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var schedule = scenario.History.ExportState().Schedules[0].Id;
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, schedule,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.History.IsApprovalWithdrawn(schedule).ShouldBeTrue();
        scenario.History.TermsAreStale(scenario.Booking.TotalPrice).ShouldBeTrue();
        scenario.History.CanInstruct(scenario.Booking.TotalPrice, scenario.Booking.Status).ShouldBeFalse();
        scenario.Booking.RemainingBalance.ShouldBe(100m);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe("ApprovalWithdrawn");
        recorded.Reason.ShouldBe(FinancialReason.ApprovalWithdrawn);
        recorded.TargetId.ShouldBe(schedule);
        recorded.Version.ShouldBe(scenario.History.Version);
    }

    [Theory]
    [InlineData("reason-is-not-a-withdrawal")]
    [InlineData("draft-quote")]
    [InlineData("unknown-record")]
    public void Only_an_approved_record_can_have_its_approval_withdrawn_and_only_for_that_reason(string rejected)
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var schedule = scenario.History.ExportState().Schedules[0].Id;
        var draftQuote = FinancialHistoryTestData.DraftQuote(scenario, 5m, false);
        var target = rejected switch
        {
            "draft-quote" => draftQuote,
            "unknown-record" => Guid.CreateVersion7(),
            _ => schedule
        };
        var reason = rejected == "reason-is-not-a-withdrawal" ? FinancialReason.TermsChanged : FinancialReason.ApprovalWithdrawn;
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, version, target, FinancialHistoryTestData.Approval(reason));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.Version.ShouldBe(version);
        scenario.History.ExportState().Withdrawals.ShouldBeEmpty();
        scenario.History.CanInstruct(scenario.Booking.TotalPrice, scenario.Booking.Status).ShouldBeTrue();
    }

    [Fact]
    public void An_approval_cannot_be_withdrawn_twice()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var schedule = scenario.History.ExportState().Schedules[0].Id;
        scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, schedule,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn)).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, schedule,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.ExportState().Withdrawals.ShouldHaveSingleItem().TargetId.ShouldBe(schedule);
    }

    [Fact]
    public void The_approval_of_superseded_terms_cannot_be_withdrawn()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var superseded = scenario.History.ExportState().Schedules[0].Id;
        var replacement = scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, 100m,
            [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value], "owner", PaymentScenario.Now).Value;
        scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, replacement,
            FinancialHistoryTestData.Approval(FinancialReason.TermsChanged), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();

        // Act
        var result = scenario.Tour.WithdrawBookingFinancialApproval(scenario.Booking.Id, scenario.History.Version, superseded,
            FinancialHistoryTestData.Approval(FinancialReason.ApprovalWithdrawn));

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.History.IsApprovalWithdrawn(superseded).ShouldBeFalse();
        scenario.History.CanInstruct(scenario.Booking.TotalPrice, scenario.Booking.Status).ShouldBeTrue();
    }

    [Theory]
    [InlineData("quote", false)]
    [InlineData("reconciliation", false)]
    [InlineData("refund", true)]
    public void An_independent_reviewer_can_review_quotes_reconciliations_and_refunds(string record, bool changesRequested)
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var receipt = scenario.RecordReceipt(100m, 0m, installment);
        var target = record switch
        {
            "quote" => FinancialHistoryTestData.DraftQuote(scenario, 5m, false),
            "reconciliation" => FinancialHistoryTestData.DraftReconciliation(scenario, receipt, 100m, null, FinancialHistoryTestData.Select(installment.Id, 100m)),
            _ => scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 10m, 0m, 10m, null, [], "refund", PaymentScenario.Now, "owner", PaymentScenario.Now).Value
        };
        scenario.History.ClearDomainEvents();

        // Act
        var result = scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, target, changesRequested, "reviewer", PaymentScenario.Now);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var review = scenario.History.ExportState().Reviews.ShouldHaveSingleItem();
        review.TargetId.ShouldBe(target);
        review.TargetRevision.ShouldBe(1);
        review.ReviewerId.ShouldBe("reviewer");
        review.ChangesRequested.ShouldBe(changesRequested);
        var recorded = scenario.History.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<FinancialLifecycleDomainEvent>();
        recorded.Operation.ShouldBe(changesRequested ? "ReviewChangesRequested" : "ReviewAccepted");
        recorded.Reason.ShouldBe(changesRequested ? FinancialReason.ReviewChangesRequested : FinancialReason.ReviewAccepted);
        recorded.SelfApproved.ShouldBeFalse();
    }

    [Fact]
    public void A_review_of_a_record_that_does_not_exist_is_rejected()
    {
        // Arrange
        var scenario = new PaymentScenario();
        scenario.ApproveSchedule();
        var version = scenario.History.Version;

        // Act
        var result = scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, version, Guid.CreateVersion7(), false, "reviewer", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["independentReviewer"]);
        scenario.History.ExportState().Reviews.ShouldBeEmpty();
        scenario.History.Version.ShouldBe(version);
    }

    [Fact]
    public void Balances_of_installments_outside_the_approved_terms_are_zero()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var draftOnly = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;
        scenario.Tour.DraftBookingPaymentSchedule(scenario.Booking.Id, 0, 100m, [draftOnly], "owner", PaymentScenario.Now).IsSuccess.ShouldBeTrue();

        // Act
        var beforeApproval = scenario.History.OutstandingFor(draftOnly.Id);
        scenario.Tour.ApproveBookingPaymentSchedule(scenario.Booking.Id, scenario.History.Version, scenario.History.ExportState().Schedules[0].Id,
            FinancialHistoryTestData.Approval(FinancialReason.InitialObligation), TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var afterApproval = scenario.History.OutstandingFor(draftOnly.Id);
        var unknown = scenario.History.OutstandingFor(Guid.CreateVersion7());

        // Assert
        beforeApproval.ShouldBe(0m);
        afterApproval.ShouldBe(100m);
        unknown.ShouldBe(0m);
    }
}
