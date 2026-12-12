using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.PaymentAccounts;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects the recipient account lifecycle commands: what is stored, what a rejection leaves untouched, and the staffing-aware verification.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentAccountCommandHandlerTests
{
    [Fact]
    public async Task Creating_an_account_stores_an_unverified_draft_owned_by_the_actor()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new CreatePaymentAccountCommandHandler(scenario.Accounts, scenario.Idempotency, scenario.Clock);
        var input = new CreatePaymentAccountDto { Label = "EUR account", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var command = new CreatePaymentAccountCommand(input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var account = scenario.Accounts.Stored.ShouldHaveSingleItem();
        account.Id.ShouldBe(result.Value);
        account.Label.ShouldBe("EUR account");
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        account.Current.CreatedBy.ShouldBe("owner");
        account.Current.CreatedAt.ShouldBe(PaymentScenario.Now);
        account.Current.Recipient.Kind.ShouldBe(PaymentAccountKind.Iban);
        account.CanDeliver(account.Current.Id).ShouldBeFalse();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task Repeating_a_creation_with_the_same_key_returns_the_first_account_and_a_changed_payload_conflicts()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var handler = new CreatePaymentAccountCommandHandler(scenario.Accounts, scenario.Idempotency, scenario.Clock);
        var input = new CreatePaymentAccountDto { Label = "EUR account", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var key = PaymentApplicationInputs.Key();
        var first = await handler.Handle(new CreatePaymentAccountCommand(input, "owner", key), ct);
        var relabelled = input with
        {
            Label = "Another label"
        };

        // Act
        var replay = await handler.Handle(new CreatePaymentAccountCommand(input, "owner", key), ct);
        var changed = await handler.Handle(new CreatePaymentAccountCommand(relabelled, "owner", key), ct);

        // Assert
        replay.Value.ShouldBe(first.Value);
        changed.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Accounts.Stored.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Creating_an_account_without_recipient_details_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new CreatePaymentAccountCommandHandler(scenario.Accounts, scenario.Idempotency, scenario.Clock);
        var input = new CreatePaymentAccountDto { Label = "EUR account", Recipient = null! };
        var command = new CreatePaymentAccountCommand(input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
        scenario.Accounts.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task Creating_an_account_whose_recipient_mixes_iban_and_pix_details_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new CreatePaymentAccountCommandHandler(scenario.Accounts, scenario.Idempotency, scenario.Clock);
        var recipient = PaymentApplicationInputs.IbanRecipient() with
        {
            PixKey = "payment@example.com",
            PixKeyType = PixKeyTypeDto.Email
        };
        var command = new CreatePaymentAccountCommand(new CreatePaymentAccountDto { Label = "EUR account", Recipient = recipient }, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
        scenario.Accounts.Stored.ShouldBeEmpty();
    }

    [Fact]
    public async Task Creating_an_account_with_a_blank_label_is_rejected_and_nothing_is_stored()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new CreatePaymentAccountCommandHandler(scenario.Accounts, scenario.Idempotency, scenario.Clock);
        var input = new CreatePaymentAccountDto { Label = " ", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var command = new CreatePaymentAccountCommand(input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        scenario.Accounts.Stored.ShouldBeEmpty();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Updating_a_verified_account_adds_a_recipient_revision_that_must_be_verified_again()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var verifiedRevision = account.Current.Id;
        var handler = new UpdatePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new UpdatePaymentAccountDto { ExpectedVersion = account.Version, Label = "Renamed", Recipient = PaymentApplicationInputs.IbanRecipient("New Recipient") };
        var command = new UpdatePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(account.Id);
        account.Label.ShouldBe("Renamed");
        account.Revisions.Count.ShouldBe(2);
        account.Current.Recipient.RecipientName.ShouldBe("New Recipient");
        account.CanDeliver(verifiedRevision).ShouldBeFalse();
        account.CanDeliver(account.Current.Id).ShouldBeFalse();
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Fact]
    public async Task Updating_an_account_without_recipient_details_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new UpdatePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new UpdatePaymentAccountDto { ExpectedVersion = account.Version, Label = "Renamed", Recipient = null! };
        var command = new UpdatePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["recipient"]);
        account.Label.ShouldBe("EUR account");
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Updating_an_account_with_an_unsupported_settlement_currency_is_rejected()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new UpdatePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var recipient = PaymentApplicationInputs.IbanRecipient() with
        {
            SettlementCurrency = "USD"
        };
        var input = new UpdatePaymentAccountDto { ExpectedVersion = account.Version, Label = "Renamed", Recipient = recipient };
        var command = new UpdatePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        account.Revisions.ShouldHaveSingleItem();
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Updating_an_unknown_account_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var handler = new UpdatePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new UpdatePaymentAccountDto { ExpectedVersion = 1, Label = "Renamed", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var command = new UpdatePaymentAccountCommand(Guid.CreateVersion7(), input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Accounts.Saved.ShouldBeEmpty();
        scenario.IdempotencyStore.CompletedCount.ShouldBe(0);
    }

    [Fact]
    public async Task Updating_an_account_against_a_stale_version_changes_nothing()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new UpdatePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new UpdatePaymentAccountDto { ExpectedVersion = account.Version + 1, Label = "Renamed", Recipient = PaymentApplicationInputs.IbanRecipient() };
        var command = new UpdatePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        account.Label.ShouldBe("EUR account");
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sole_admin_verifies_their_own_account_and_it_becomes_deliverable()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new VerifyPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock, scenario.Staffing);
        var input = new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Method = PaymentAccountVerificationMethodDto.BankStatement,
            CheckedAt = PaymentScenario.Now,
            IndependentCheckAttested = true,
            Confirmed = true
        };
        var command = new VerifyPaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        account.Status.ShouldBe(PaymentAccountStatus.Verified);
        account.Current.VerifiedBy.ShouldBe("owner");
        account.Current.VerificationMethod.ShouldBe(PaymentAccountVerificationMethod.BankStatement);
        account.Current.VerifiedActiveStaffCount.ShouldBe(1);
        account.CanDeliver(account.Current.Id).ShouldBeTrue();
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Fact]
    public async Task With_two_active_staff_the_creator_cannot_verify_their_own_account()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var account = scenario.AddDraftAccount();
        var handler = new VerifyPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock, scenario.Staffing);
        var input = new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Method = PaymentAccountVerificationMethodDto.BankStatement,
            CheckedAt = PaymentScenario.Now,
            IndependentCheckAttested = true,
            Confirmed = true
        };
        var command = new VerifyPaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Verifying_with_an_undefined_method_is_rejected_before_staffing_is_read()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new VerifyPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock, scenario.Staffing);
        var input = new VerifyPaymentAccountDto
        {
            ExpectedVersion = account.Version,
            Method = (PaymentAccountVerificationMethodDto)999,
            CheckedAt = PaymentScenario.Now,
            IndependentCheckAttested = true,
            Confirmed = true
        };
        var command = new VerifyPaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["Method"]);
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        scenario.StaffDirectory.Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task Retiring_a_verified_account_makes_it_inactive_and_undeliverable()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var handler = new RetirePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new RetirePaymentAccountDto { ExpectedVersion = account.Version, Reason = PaymentAccountReasonDto.AccountReplaced, Confirmed = true };
        var command = new RetirePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        account.Status.ShouldBe(PaymentAccountStatus.Inactive);
        account.CanDeliver(account.Current.Id).ShouldBeFalse();
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Theory]
    [InlineData((PaymentAccountReasonDto)999, true, "Reason")]
    [InlineData(PaymentAccountReasonDto.DraftCreated, true, "retirement")]
    [InlineData(PaymentAccountReasonDto.NoLongerUsed, false, "retirement")]
    public async Task Retiring_without_a_confirmed_retirement_reason_keeps_the_account_verified(PaymentAccountReasonDto reason, bool confirmed, string expectedField)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var handler = new RetirePaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new RetirePaymentAccountDto { ExpectedVersion = account.Version, Reason = reason, Confirmed = confirmed };
        var command = new RetirePaymentAccountCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
        account.Status.ShouldBe(PaymentAccountStatus.Verified);
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(PaymentAccountReviewOutcomeDto.Approved, PaymentAccountReviewOutcome.Approved, false)]
    [InlineData(PaymentAccountReviewOutcomeDto.ChangesRequested, PaymentAccountReviewOutcome.ChangesRequested, true)]
    public async Task Another_person_records_a_review_of_the_current_account_revision(
        PaymentAccountReviewOutcomeDto outcome, PaymentAccountReviewOutcome expected, bool requiresAttention)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new ReviewPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new ReviewPaymentAccountDto { ExpectedVersion = account.Version, Outcome = outcome };
        var command = new ReviewPaymentAccountCommand(account.Id, input, "reviewer", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        account.ReviewedBy.ShouldBe("reviewer");
        account.ReviewedAt.ShouldBe(PaymentScenario.Now);
        account.ReviewOutcome.ShouldBe(expected);
        account.RequiresAttention.ShouldBe(requiresAttention);
        account.Status.ShouldBe(PaymentAccountStatus.Draft);
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Theory]
    [InlineData((PaymentAccountReviewOutcomeDto)999, "reviewer", ResultStatus.Invalid)]
    [InlineData(PaymentAccountReviewOutcomeDto.None, "reviewer", ResultStatus.Invalid)]
    [InlineData(PaymentAccountReviewOutcomeDto.Approved, "owner", ResultStatus.Conflict)]
    public async Task A_review_with_no_outcome_or_by_the_creator_is_not_recorded(PaymentAccountReviewOutcomeDto outcome, string actorId, ResultStatus expected)
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddDraftAccount();
        var handler = new ReviewPaymentAccountCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new ReviewPaymentAccountDto { ExpectedVersion = account.Version, Outcome = outcome };
        var command = new ReviewPaymentAccountCommand(account.Id, input, actorId, PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expected);
        account.ReviewedBy.ShouldBeNull();
        scenario.Accounts.Saved.ShouldBeEmpty();
    }

    [Fact]
    public async Task Withdrawing_verification_makes_the_account_undeliverable_until_it_is_verified_again()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var handler = new WithdrawPaymentAccountVerificationCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new WithdrawPaymentAccountVerificationDto { ExpectedVersion = account.Version, Confirmed = true };
        var command = new WithdrawPaymentAccountVerificationCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        account.Status.ShouldNotBe(PaymentAccountStatus.Verified);
        account.CanDeliver(account.Current.Id).ShouldBeFalse();
        scenario.Accounts.Saved.ShouldHaveSingleItem().ShouldBeSameAs(account);
    }

    [Fact]
    public async Task An_unconfirmed_withdrawal_keeps_the_account_verified()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var handler = new WithdrawPaymentAccountVerificationCommandHandler(scenario.AccountOperations, scenario.Clock);
        var input = new WithdrawPaymentAccountVerificationDto { ExpectedVersion = account.Version, Confirmed = false };
        var command = new WithdrawPaymentAccountVerificationCommand(account.Id, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["confirmation"]);
        account.Status.ShouldBe(PaymentAccountStatus.Verified);
        scenario.Accounts.Saved.ShouldBeEmpty();
    }
}
