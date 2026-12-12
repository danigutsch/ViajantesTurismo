using TestTraits = ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure.TestTraits;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Domain.Staff;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(SharedKernel.Testing.TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.PaymentsCapability)]
public sealed class StaffingAwareReviewTests
{
    private static readonly ActiveStaff SoleOwner = ActiveStaff.Of(["owner"]);
    private static readonly ActiveStaff TwoStaff = ActiveStaff.Of(["owner", "reviewer"]);

    [Fact]
    public void A_sole_admin_verifies_their_own_account_and_the_revision_records_one_active_member()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", SoleOwner);

        // Assert
        verified.IsSuccess.ShouldBeTrue();
        account.Current.IsSelfApproved.ShouldBeTrue();
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
        account.GetDomainEvents().OfType<PaymentAccountLifecycleDomainEvent>().Last().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public void With_two_active_members_the_creator_cannot_verify_without_an_independent_review()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", TwoStaff);

        // Assert
        verified.Status.ShouldBe(ResultStatus.Conflict);
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
    }

    [Fact]
    public void With_two_active_members_the_creators_own_review_is_rejected_with_the_existing_error()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();

        // Act
        var reviewed = account.Review(account.Version, "owner", PaymentScenario.Now, PaymentAccountReviewOutcome.Approved);

        // Assert
        reviewed.ShouldBe(PaymentAccountErrors.IndependentReviewerRequired());
    }

    [Fact]
    public void With_two_active_members_an_accepted_review_by_another_active_member_completes_verification()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        account.Review(account.Version, "reviewer", PaymentScenario.Now, PaymentAccountReviewOutcome.Approved).IsSuccess.ShouldBeTrue();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", TwoStaff);

        // Assert
        verified.IsSuccess.ShouldBeTrue();
        account.Current.VerifiedActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public void A_review_by_a_deactivated_member_cannot_satisfy_the_requirement()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        account.Review(account.Version, "former", PaymentScenario.Now, PaymentAccountReviewOutcome.Approved).IsSuccess.ShouldBeTrue();

        // Act
        var verified = StaffingAwareReviewTestData.Verify(account, "owner", TwoStaff);

        // Assert
        verified.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void Rehydration_rejects_a_stored_self_verification_that_claims_two_active_members_without_review()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", SoleOwner).IsSuccess.ShouldBeTrue();
        var state = account.ExportState();
        var claimed = state with
        {
            Revisions = [state.Revisions[0] with { VerifiedActiveStaffCount = 2 }]
        };

        // Act
        var sole = PaymentAccount.Restore(state);
        var tampered = PaymentAccount.Restore(claimed);

        // Assert
        sole.IsSuccess.ShouldBeTrue();
        sole.Value.Current.VerifiedActiveStaffCount.ShouldBe(1);
        tampered.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void A_sole_admin_approves_their_own_schedule_and_the_approval_records_one_active_member()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);

        // Act
        var approved = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", SoleOwner);

        // Assert
        approved.IsSuccess.ShouldBeTrue();
        var terms = scenario.History.ApprovedSchedule.ShouldNotBeNull();
        terms.SelfApproved.ShouldBeTrue();
        terms.Approval.ShouldNotBeNull().ActiveStaffCount.ShouldBe(1);
        scenario.History.GetDomainEvents().OfType<FinancialLifecycleDomainEvent>().Last().ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public void With_two_active_members_a_self_approved_schedule_needs_an_accepted_independent_review()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);

        // Act
        var withoutReview = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", TwoStaff);
        var ownReview = scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, schedule, false, "owner", PaymentScenario.Now);
        scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, schedule, true, "reviewer", PaymentScenario.Now).IsSuccess.ShouldBeTrue();
        var afterChangesRequested = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", TwoStaff);
        scenario.Tour.ReviewBookingFinancialRecord(scenario.Booking.Id, scenario.History.Version, schedule, false, "reviewer", PaymentScenario.Now).IsSuccess.ShouldBeTrue();
        var afterAcceptance = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", TwoStaff);

        // Assert
        withoutReview.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
        ownReview.ShouldBe(FinancialErrors.Invalid("independentReviewer").ConvertError<Guid>());
        afterChangesRequested.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
        afterAcceptance.IsSuccess.ShouldBeTrue();
        scenario.History.ApprovedSchedule.ShouldNotBeNull().Approval.ShouldNotBeNull().ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public void With_two_active_members_a_different_active_approver_is_the_independent_person()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);

        // Act
        var formerApprover = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "former", TwoStaff);
        var otherApprover = StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "reviewer", TwoStaff);

        // Assert
        formerApprover.IsFailure.ShouldBeTrue();
        otherApprover.IsSuccess.ShouldBeTrue();
        scenario.History.ApprovedSchedule.ShouldNotBeNull().SelfApproved.ShouldBeFalse();
    }

    [Fact]
    public void With_two_active_members_quotes_reconciliations_and_refunds_follow_the_same_rule()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var installment = scenario.ApproveSchedule();
        var quote = StaffingAwareReviewTestData.DraftQuote(scenario);
        var receipt = scenario.RecordReceipt(120m, 0m, installment);
        var reconciliation = scenario.Tour.DraftBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, receipt, 120m, null,
            [InstallmentAllocation.Create(installment.Id, 100m).Value], "owner", PaymentScenario.Now).Value;

        // Act
        var quoteApproval = scenario.Tour.ApproveBookingPaymentQuote(scenario.Booking.Id, scenario.History.Version, quote,
            FinancialApproval.Create("owner", PaymentScenario.Now, FinancialReason.QuoteAgreed, true).Value, TwoStaff);
        var reconciliationApproval = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, reconciliation,
            FinancialApproval.Create("owner", PaymentScenario.Now, FinancialReason.ExcessReceipt, true).Value, TwoStaff);
        var soleReconciliation = scenario.Tour.ApproveBookingReceiptReconciliation(scenario.Booking.Id, scenario.History.Version, reconciliation,
            FinancialApproval.Create("owner", PaymentScenario.Now, FinancialReason.ExcessReceipt, true).Value, SoleOwner);
        var refund = scenario.Tour.DraftBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, receipt, 20m, 20m, 20m, null, [], "excess-return",
            PaymentScenario.Now, "owner", PaymentScenario.Now).Value;
        var refundApproval = scenario.Tour.ApproveBookingPaymentRefund(scenario.Booking.Id, scenario.History.Version, refund,
            FinancialApproval.Create("owner", PaymentScenario.Now, FinancialReason.RefundPerformed, true).Value, TwoStaff);

        // Assert
        quoteApproval.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
        reconciliationApproval.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
        soleReconciliation.IsSuccess.ShouldBeTrue();
        refundApproval.ShouldBe(FinancialErrors.IndependentReviewRequired().ConvertError<Guid>());
    }

    [Fact]
    public void Rehydration_rejects_a_stored_self_approval_that_claims_two_active_members_without_review()
    {
        // Arrange
        var scenario = new PaymentScenario();
        var schedule = StaffingAwareReviewTestData.DraftSchedule(scenario);
        StaffingAwareReviewTestData.ApproveSchedule(scenario, schedule, "owner", SoleOwner).IsSuccess.ShouldBeTrue();
        var state = scenario.History.ExportState();
        var stored = state.Schedules[0];
        var claimed = state with
        {
            Schedules = [stored with { Approval = stored.Approval.ShouldNotBeNull() with { ActiveStaffCount = 2 } }]
        };
        var invalidCount = state with
        {
            Schedules = [stored with { Approval = stored.Approval.ShouldNotBeNull() with { ActiveStaffCount = 0 } }]
        };

        // Act
        var sole = BookingFinancialHistory.Restore(state);
        var tampered = BookingFinancialHistory.Restore(claimed);
        var zero = BookingFinancialHistory.Restore(invalidCount);

        // Assert
        sole.IsSuccess.ShouldBeTrue();
        tampered.IsFailure.ShouldBeTrue();
        zero.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(1, "owner", null, true)]
    [InlineData(2, "owner", null, false)]
    [InlineData(2, "owner", "owner", false)]
    [InlineData(2, "owner", "reviewer", true)]
    [InlineData(2, "reviewer", null, true)]
    [InlineData(2, "owner", "former", false)]
    public void The_independent_review_rule_depends_on_the_active_count(int active, string approver, string? acceptedReviewer, bool expected)
    {
        // Arrange
        var staffing = active == 1 ? SoleOwner : TwoStaff;

        // Act
        var satisfied = IndependentReview.IsSatisfied(staffing, "owner", approver, acceptedReviewer, PaymentScenario.Now);

        // Assert
        satisfied.ShouldBe(expected);
    }

    [Theory]
    [InlineData(null, "owner", null, false)]
    [InlineData(0, "reviewer", null, false)]
    [InlineData(1, "owner", null, true)]
    [InlineData(2, "owner", null, false)]
    [InlineData(2, "owner", "owner", false)]
    [InlineData(2, "owner", "reviewer", true)]
    [InlineData(3, "reviewer", null, true)]
    public void A_stored_completion_is_consistent_only_with_the_active_count_it_recorded(
        int? recordedCount, string approver, string? acceptedReviewer, bool expected)
    {
        // Arrange
        const string creator = "owner";

        // Act
        var consistent = IndependentReview.IsConsistent(recordedCount, creator, approver, acceptedReviewer);

        // Assert
        consistent.ShouldBe(expected);
    }
}
