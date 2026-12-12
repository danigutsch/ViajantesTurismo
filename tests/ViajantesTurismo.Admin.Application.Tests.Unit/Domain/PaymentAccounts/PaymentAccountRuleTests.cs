using SharedKernel.BuildingBlocks;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Domain.PaymentAccounts;

/// <summary>Protects the lifecycle rules of payment accounts: drafting, verifying, reviewing, withdrawing and retiring.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentAccountRuleTests
{
    [Theory]
    [InlineData("blank-label")]
    [InlineData("padded-label")]
    [InlineData("overlong-label")]
    [InlineData("control-character-label")]
    [InlineData("blank-actor")]
    [InlineData("overlong-actor")]
    [InlineData("missing-clock")]
    [InlineData("local-clock")]
    public void An_account_draft_needs_a_clean_label_an_identified_actor_and_a_UTC_instant(string invalid)
    {
        // Arrange
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;
        var label = invalid switch
        {
            "blank-label" => " ",
            "padded-label" => " EUR account ",
            "overlong-label" => new string('a', AdminDomainLimits.MaxNameLength + 1),
            "control-character-label" => "EUR\naccount",
            _ => "EUR account"
        };
        var actor = invalid switch
        {
            "blank-actor" => " ",
            "overlong-actor" => new string('a', 257),
            _ => "owner"
        };
        var now = invalid switch
        {
            "missing-clock" => default,
            "local-clock" => PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)),
            _ => PaymentScenario.Now
        };

        // Act
        var result = PaymentAccount.Create(Guid.CreateVersion7(), label, recipient, actor, now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["account"]);
    }

    [Fact]
    public void Drafting_an_account_raises_a_metadata_only_event_that_can_be_cleared_after_dispatch()
    {
        // Arrange
        var recipient = PaymentRecipientDetails.CreateIban("Recipient", "DE89370400440532013000", "COBADEFFXXX", Currency.Eur).Value;

        // Act
        var account = PaymentAccount.Create(Guid.CreateVersion7(), "EUR account", recipient, "owner", PaymentScenario.Now).Value;
        var raised = account.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<PaymentAccountLifecycleDomainEvent>();
        account.ClearDomainEvents();

        // Assert
        raised.AccountId.ShouldBe(account.Id);
        raised.Revision.ShouldBe(1);
        raised.ActorId.ShouldBe("owner");
        raised.OccurredAt.ShouldBe(PaymentScenario.Now);
        raised.Reason.ShouldBe(PaymentAccountReason.DraftCreated);
        raised.SelfApproved.ShouldBeFalse();
        raised.ActiveStaffCount.ShouldBeNull();
        account.GetDomainEvents().ShouldBeEmpty();
        account.Label.ShouldBe("EUR account");
        account.Version.ShouldBe(1);
    }

    [Theory]
    [InlineData("revise")]
    [InlineData("verify")]
    [InlineData("review")]
    [InlineData("withdraw-verification")]
    [InlineData("retire")]
    public void Every_account_command_conflicts_when_it_was_prepared_against_a_stale_revision(string command)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var current = account.Version;
        var stale = current - 1;
        var now = PaymentScenario.Now;

        // Act
        var result = command switch
        {
            "revise" => account.Revise(stale, "Changed", account.Current.Recipient, "owner", now),
            "verify" => account.Verify(stale, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin),
            "review" => account.Review(stale, "reviewer", now, PaymentAccountReviewOutcome.Approved),
            "withdraw-verification" => account.WithdrawVerification(stale, "owner", now, true),
            "retire" => account.Retire(stale, "owner", now, PaymentAccountReason.NoLongerUsed, true),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        account.Version.ShouldBe(current);
        account.Status.ShouldBe(PaymentAccountStatus.Verified);
        account.Current.Number.ShouldBe(1);
    }

    [Theory]
    [InlineData("blank-actor")]
    [InlineData("control-character-actor")]
    [InlineData("missing-clock")]
    [InlineData("local-clock")]
    [InlineData("clock-before-the-last-action")]
    public void An_account_change_needs_an_identified_actor_and_a_UTC_instant_not_before_the_last_action(string invalid)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var version = account.Version;
        var actor = invalid switch
        {
            "blank-actor" => " ",
            "control-character-actor" => "reviewer\n",
            _ => "reviewer"
        };
        var now = invalid switch
        {
            "missing-clock" => default,
            "local-clock" => PaymentScenario.Now.ToOffset(TimeSpan.FromHours(1)),
            "clock-before-the-last-action" => PaymentScenario.Now.AddSeconds(-1),
            _ => PaymentScenario.Now
        };

        // Act
        var result = account.Review(version, actor, now, PaymentAccountReviewOutcome.Approved);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["action"]);
        account.ReviewOutcome.ShouldBe(PaymentAccountReviewOutcome.None);
        account.Version.ShouldBe(version);
    }

    [Fact]
    public void Revising_with_an_invalid_label_keeps_the_current_recipient_revision()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var version = account.Version;

        // Act
        var result = account.Revise(version, " padded ", account.Current.Recipient, "owner", PaymentScenario.Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["label"]);
        account.Label.ShouldBe("EUR account");
        account.Current.Number.ShouldBe(1);
        account.Version.ShouldBe(version);
    }

    [Theory]
    [InlineData("missing-check-instant")]
    [InlineData("local-check-instant")]
    [InlineData("check-after-verification")]
    [InlineData("no-method")]
    [InlineData("undefined-method")]
    public void Verification_needs_a_defined_check_method_and_a_UTC_check_instant_not_in_the_future(string invalid)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var now = PaymentScenario.Now;
        var checkedAt = invalid switch
        {
            "missing-check-instant" => default,
            "local-check-instant" => now.ToOffset(TimeSpan.FromHours(1)),
            "check-after-verification" => now.AddSeconds(1),
            _ => now
        };
        var method = invalid switch
        {
            "no-method" => PaymentAccountVerificationMethod.None,
            "undefined-method" => (PaymentAccountVerificationMethod)999,
            _ => PaymentAccountVerificationMethod.BankStatement
        };

        // Act
        var result = account.Verify(account.Version, "owner", now, method, checkedAt, true, true, TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["attestation"]);
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        account.Current.VerifiedBy.ShouldBeNull();
    }

    [Fact]
    public void Verifying_records_the_attested_check_on_the_revision_and_raises_a_bank_check_event()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var now = PaymentScenario.Now;
        var checkedAt = now.AddHours(-1);
        account.ClearDomainEvents();

        // Act
        var result = account.Verify(account.Version, "owner", now, PaymentAccountVerificationMethod.RecipientConfirmation, checkedAt, true, true, TestStaffing.SoleAdmin);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        account.Current.VerificationMethod.ShouldBe(PaymentAccountVerificationMethod.RecipientConfirmation);
        account.Current.CheckedAt.ShouldBe(checkedAt);
        account.Current.VerifiedAt.ShouldBe(now);
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
        var raised = account.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<PaymentAccountLifecycleDomainEvent>();
        raised.Reason.ShouldBe(PaymentAccountReason.BankCheckConfirmed);
        raised.SelfApproved.ShouldBeTrue();
        raised.ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public void A_verified_account_cannot_be_verified_again_without_a_new_revision()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var version = account.Version;

        // Act
        var result = StaffingAwareReviewTestData.Verify(account, "second", TestStaffing.SoleAdmin);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        account.Current.VerifiedBy.ShouldBe("owner");
        account.Version.ShouldBe(version);
    }

    [Fact]
    public void An_independent_review_needs_an_explicit_outcome_and_an_accepted_one_is_audited()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        account.ClearDomainEvents();

        // Act
        var undecided = account.Review(account.Version, "reviewer", PaymentScenario.Now, PaymentAccountReviewOutcome.None);
        var accepted = account.Review(account.Version, "reviewer", PaymentScenario.Now, PaymentAccountReviewOutcome.Approved);

        // Assert
        undecided.Status.ShouldBe(ResultStatus.Invalid);
        undecided.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["reviewOutcome"]);
        accepted.IsSuccess.ShouldBeTrue();
        account.ReviewOutcome.ShouldBe(PaymentAccountReviewOutcome.Approved);
        account.ReviewedBy.ShouldBe("reviewer");
        account.ReviewedAt.ShouldBe(PaymentScenario.Now);
        account.RequiresAttention.ShouldBeFalse();
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        account.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<PaymentAccountLifecycleDomainEvent>().Reason.ShouldBe(PaymentAccountReason.ReviewAccepted);
    }

    [Fact]
    public void Verification_is_withdrawn_only_from_a_verified_account_and_only_with_confirmation()
    {
        // Arrange
        var draft = StaffingAwareReviewTestData.DraftAccount();
        var verified = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(verified, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        verified.ClearDomainEvents();

        // Act
        var fromDraft = draft.WithdrawVerification(draft.Version, "owner", PaymentScenario.Now, true);
        var unconfirmed = verified.WithdrawVerification(verified.Version, "owner", PaymentScenario.Now, false);
        var withdrawn = verified.WithdrawVerification(verified.Version, "owner", PaymentScenario.Now, true);

        // Assert
        fromDraft.Status.ShouldBe(ResultStatus.Conflict);
        draft.Current.Number.ShouldBe(1);
        unconfirmed.Status.ShouldBe(ResultStatus.Invalid);
        unconfirmed.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["confirmation"]);
        withdrawn.IsSuccess.ShouldBeTrue();
        verified.Status.ShouldBe(PaymentAccountStatus.Draft);
        verified.Current.Number.ShouldBe(2);
        verified.Current.VerifiedBy.ShouldBeNull();
        var raised = verified.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<PaymentAccountLifecycleDomainEvent>();
        raised.Reason.ShouldBe(PaymentAccountReason.ApprovalWithdrawn);
        raised.Revision.ShouldBe(2);
    }

    [Theory]
    [InlineData(false, PaymentAccountReason.NoLongerUsed)]
    [InlineData(true, PaymentAccountReason.DraftCreated)]
    [InlineData(true, PaymentAccountReason.None)]
    public void Retirement_needs_confirmation_and_a_retirement_reason(bool confirmed, PaymentAccountReason reason)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var revision = account.Current.Id;

        // Act
        var result = account.Retire(account.Version, "owner", PaymentScenario.Now, reason, confirmed);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["retirement"]);
        account.Status.ShouldBe(PaymentAccountStatus.Verified);
        account.CanDeliver(revision).ShouldBeTrue();
    }

    [Theory]
    [InlineData("verify")]
    [InlineData("review")]
    [InlineData("withdraw-verification")]
    [InlineData("retire-again")]
    public void A_retired_account_accepts_no_further_command(string command)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var now = PaymentScenario.Now;
        account.Retire(account.Version, "owner", now, PaymentAccountReason.AccountReplaced, true).IsSuccess.ShouldBeTrue();
        var version = account.Version;

        // Act
        var result = command switch
        {
            "verify" => account.Verify(version, "owner", now, PaymentAccountVerificationMethod.BankStatement, now, true, true, TestStaffing.SoleAdmin),
            "review" => account.Review(version, "reviewer", now, PaymentAccountReviewOutcome.Approved),
            "withdraw-verification" => account.WithdrawVerification(version, "owner", now, true),
            "retire-again" => account.Retire(version, "owner", now, PaymentAccountReason.NoLongerUsed, true),
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        account.Status.ShouldBe(PaymentAccountStatus.Inactive);
        account.Version.ShouldBe(version);
    }

    [Theory]
    [InlineData("missing-state")]
    [InlineData("unverified-revision-with-a-check-instant")]
    [InlineData("unverified-revision-with-a-check-method")]
    [InlineData("unverified-revision-with-a-staff-count")]
    [InlineData("verified-with-no-active-staff")]
    [InlineData("verified-without-a-staff-count")]
    public void Stored_accounts_with_verification_evidence_on_an_unverified_revision_or_impossible_staffing_fail_to_restore(string corruption)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        account.WithdrawVerification(account.Version, "owner", PaymentScenario.Now, true).IsSuccess.ShouldBeTrue();
        var state = account.ExportState();
        var verified = state.Revisions[0];
        var draft = state.Revisions[1];
        var corrupt = corruption switch
        {
            "missing-state" => null,
            "unverified-revision-with-a-check-instant" => state with { Revisions = [verified, draft with { CheckedAt = PaymentScenario.Now }] },
            "unverified-revision-with-a-check-method" => state with { Revisions = [verified, draft with { Method = PaymentAccountVerificationMethod.BankStatement }] },
            "unverified-revision-with-a-staff-count" => state with { Revisions = [verified, draft with { VerifiedActiveStaffCount = 1 }] },
            "verified-with-no-active-staff" => state with { Revisions = [verified with { VerifiedActiveStaffCount = 0 }, draft] },
            "verified-without-a-staff-count" => state with { Revisions = [verified with { VerifiedActiveStaffCount = null }, draft] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = PaymentAccount.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        PaymentAccount.Restore(state).Value.Status.ShouldBe(PaymentAccountStatus.Draft);
    }

    [Theory]
    [InlineData("missing-review-entry")]
    [InlineData("missing-revision-entry")]
    public void Stored_accounts_with_a_missing_review_or_revision_entry_fail_to_restore(string corruption)
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        StaffingAwareReviewTestData.Verify(account, "owner", TestStaffing.SoleAdmin).IsSuccess.ShouldBeTrue();
        var state = account.ExportState();
        var corrupt = corruption switch
        {
            "missing-review-entry" => state with { Reviews = [.. state.Reviews, null!], Version = state.Version + 1 },
            "missing-revision-entry" => state with { Revisions = [.. state.Revisions, null!], Version = state.Version + 1 },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption))
        };

        // Act
        var restored = PaymentAccount.Restore(corrupt);

        // Assert
        restored.Status.ShouldBe(ResultStatus.Invalid);
        PaymentAccount.Restore(state).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Accounts_revisions_and_their_stored_snapshots_never_print_recipient_details()
    {
        // Arrange
        var account = StaffingAwareReviewTestData.DraftAccount();
        var state = account.ExportState();
        object[] values = [account, account.Current, account.Current.Recipient, state, state.Revisions[0], state.Revisions[0].Recipient];

        // Act
        var printed = values.Select(value => (Expected: $"{value.GetType().Name} [redacted]", Actual: value.ToString())).ToArray();

        // Assert
        printed.ShouldAllSatisfy(item => item.Actual.ShouldBe(item.Expected));
    }
}
