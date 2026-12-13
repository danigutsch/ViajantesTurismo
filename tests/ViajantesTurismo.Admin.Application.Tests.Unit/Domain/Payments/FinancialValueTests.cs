using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.Payments;

/// <summary>Protects the validation, equality and redaction of the financial value objects.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class FinancialValueTests
{
    [Fact]
    public void An_independent_review_decision_records_the_reviewed_revision_and_compares_by_value()
    {
        // Arrange
        var target = Guid.CreateVersion7();

        // Act
        var decision = FinancialReviewDecision.Create(target, 2, "owner", "reviewer", PaymentScenario.Now, true).Value;
        var same = FinancialReviewDecision.Create(target, 2, "another-owner", "reviewer", PaymentScenario.Now, true).Value;
        var accepted = FinancialReviewDecision.Create(target, 2, "owner", "reviewer", PaymentScenario.Now, false).Value;

        // Assert
        decision.TargetId.ShouldBe(target);
        decision.Revision.ShouldBe(2);
        decision.ReviewerId.ShouldBe("reviewer");
        decision.ReviewedAt.ShouldBe(PaymentScenario.Now);
        decision.ChangesRequested.ShouldBeTrue();
        decision.ShouldBe(same);
        decision.ShouldNotBe(accepted);
    }

    [Theory]
    [InlineData("no-target")]
    [InlineData("revision-before-the-first")]
    [InlineData("blank-creator")]
    [InlineData("blank-reviewer")]
    [InlineData("reviewer-is-the-creator")]
    [InlineData("missing-clock")]
    [InlineData("local-clock")]
    public void A_review_decision_needs_a_target_revision_and_a_reviewer_other_than_the_creator_at_a_UTC_instant(string invalid)
    {
        // Arrange
        var target = invalid == "no-target" ? Guid.Empty : Guid.CreateVersion7();
        var revision = invalid == "revision-before-the-first" ? 0 : 1;
        var creator = invalid == "blank-creator" ? " " : "owner";
        var reviewer = invalid switch
        {
            "blank-reviewer" => " ",
            "reviewer-is-the-creator" => "owner",
            _ => "reviewer"
        };
        var now = invalid switch
        {
            "missing-clock" => default,
            "local-clock" => PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)),
            _ => PaymentScenario.Now
        };

        // Act
        var result = FinancialReviewDecision.Create(target, revision, creator, reviewer, now, false);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["independentReviewer"]);
    }

    [Theory]
    [InlineData(false, "10")]
    [InlineData(true, "0")]
    [InlineData(true, "-1")]
    [InlineData(true, "10.001")]
    public void A_selected_allocation_needs_a_target_and_an_exact_positive_euro_amount(bool withTarget, string amountText)
    {
        // Arrange
        var target = withTarget ? Guid.CreateVersion7() : Guid.Empty;
        var amount = decimal.Parse(amountText, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var result = InstallmentAllocation.Create(target, amount);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["allocation"]);
    }

    [Fact]
    public void Selected_allocations_compare_by_target_and_amount()
    {
        // Arrange
        var target = Guid.CreateVersion7();

        // Act
        var selection = InstallmentAllocation.Create(target, 10m).Value;
        var same = InstallmentAllocation.Create(target, 10m).Value;
        var otherAmount = InstallmentAllocation.Create(target, 10.01m).Value;
        var otherTarget = InstallmentAllocation.Create(Guid.CreateVersion7(), 10m).Value;

        // Assert
        selection.ShouldBe(same);
        selection.ShouldNotBe(otherAmount);
        selection.ShouldNotBe(otherTarget);
    }

    [Theory]
    [InlineData("missing-installments")]
    [InlineData("sub-cent-booking-price")]
    [InlineData("negative-booking-price")]
    public void Draft_terms_need_installments_and_an_exact_positive_booking_price(string invalid)
    {
        // Arrange
        IReadOnlyList<PaymentInstallment> installments = invalid == "missing-installments" ? null! : [PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value];
        var bookingPrice = invalid switch
        {
            "sub-cent-booking-price" => 100.001m,
            "negative-booking-price" => -100m,
            _ => 100m
        };

        // Act
        var result = PaymentScheduleRevision.Create(1, Currency.Eur, 100m, bookingPrice, installments, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["schedule"]);
    }

    [Fact]
    public void Draft_terms_are_not_self_approved_and_stored_terms_that_no_longer_add_up_fail_to_restore()
    {
        // Arrange
        var installment = PaymentInstallment.Create(100m, PaymentScenario.DueDate).Value;
        var draft = PaymentScheduleRevision.Create(1, Currency.Eur, 100m, 100m, [installment], "owner", PaymentScenario.Now).Value;
        var stored = draft.ExportState();

        // Act
        var restored = PaymentScheduleRevision.Restore(stored, Currency.Eur);
        var inconsistent = PaymentScheduleRevision.Restore(stored with
        {
            Obligation = 120m
        }, Currency.Eur);

        // Assert
        draft.SelfApproved.ShouldBeFalse();
        restored.Value.Id.ShouldBe(draft.Id);
        restored.Value.Installments.ShouldHaveSingleItem().Id.ShouldBe(installment.Id);
        inconsistent.Status.ShouldBe(ResultStatus.Invalid);
        inconsistent.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["installments"]);
    }

    [Fact]
    public void Financial_values_never_print_amounts_rates_or_references_in_diagnostics()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var instruction = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "secret-reference", PaymentScenario.Now).Value;
        object[] values =
        [
            scenario.History,
            instruction,
            instruction.Installments[0],
            AgreedFxQuote.Create(Currency.Brl, 5.4321m, "secret-bank", "secret-reference", PaymentScenario.Now, PaymentScenario.Now.AddHours(1), PaymentScenario.Now).Value,
            PaymentMoney.Create(1234.56m, Currency.Eur).Value,
            ReceiptSettlement.Create(Currency.Eur, 1234.56m, 1.23m).Value,
            InstallmentAllocation.Create(Guid.CreateVersion7(), 1234.56m).Value
        ];

        // Act
        var printed = values.Select(value => (Expected: $"{value.GetType().Name} [redacted]", Actual: value.ToString())).ToArray();

        // Assert
        printed.ShouldAllSatisfy(item => item.Actual.ShouldBe(item.Expected));
    }

    [Fact]
    public void Stored_financial_records_never_print_their_content_in_diagnostics()
    {
        // Arrange
        var state = PaymentStoredStateScenario.Create();
        object[] records =
        [
            state,
            state.Schedules[0],
            state.Schedules[0].Installments[0],
            state.Schedules[0].Approval.ShouldNotBeNull(),
            state.Quotes[0],
            state.Receipts[0],
            state.Receipts[0].ProposedAllocations[0],
            state.Reconciliations[0],
            state.Allocations[0],
            state.Releases[0],
            state.Refunds[0],
            state.RefundCorrections[0],
            state.Reversals[0],
            state.Reviews[0],
            state.Withdrawals[0]
        ];

        // Act
        var printed = records.Select(record => (Expected: $"{record.GetType().Name} [redacted]", Actual: record.ToString())).ToArray();

        // Assert
        printed.ShouldAllSatisfy(item => item.Actual.ShouldBe(item.Expected));
    }

    [Fact]
    public void Stored_payment_instruction_terms_never_print_their_content_in_diagnostics()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var terms = scenario.Tour.CreateBookingPaymentInstruction(scenario.Booking.Id, FinancialHistoryTestData.VerifiedEuroAccount(), [installment.Id], null, "secret-reference", PaymentScenario.Now).Value.ExportState();
        object[] records = [terms, terms.Installments[0]];

        // Act
        var printed = records.Select(record => (Expected: $"{record.GetType().Name} [redacted]", Actual: record.ToString())).ToArray();

        // Assert
        printed.ShouldAllSatisfy(item => item.Actual.ShouldBe(item.Expected));
    }
}
