using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects instruction approval: explicit confirmation, revision preconditions, eligibility and the staffing-aware second-person rule.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionApprovalTests
{
    [Theory]
    [InlineData(PaymentInstructionAuditOperation.Approved, FinancialReasonDto.InstructionApproved, false)]
    [InlineData(PaymentInstructionAuditOperation.Approved, FinancialReasonDto.InstructionFinalized, true)]
    [InlineData(PaymentInstructionAuditOperation.Finalized, FinancialReasonDto.InstructionApproved, true)]
    [InlineData(PaymentInstructionAuditOperation.ApprovalWithdrawn, FinancialReasonDto.InstructionVoided, true)]
    [InlineData(PaymentInstructionAuditOperation.Voided, FinancialReasonDto.ApprovalWithdrawn, true)]
    [InlineData(PaymentInstructionAuditOperation.Generated, FinancialReasonDto.InstructionGenerated, true)]
    public async Task A_lifecycle_action_without_its_own_confirmed_reason_is_rejected_before_any_command_is_sent(
        PaymentInstructionAuditOperation operation, FinancialReasonDto reason, bool confirmed)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = PaymentApplicationInputs.Change(scenario.DocumentVersion(documentId), reason, confirmed);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), operation, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["confirmation"]);
        scenario.Sender.Sent.ShouldBeEmpty();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }

    [Fact]
    public async Task Changing_an_unknown_instruction_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var input = PaymentApplicationInputs.Change(0, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(Guid.CreateVersion7(), input, "owner", PaymentApplicationInputs.Key(),
            PaymentInstructionAuditOperation.Approved, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sole_admin_approves_their_own_instruction_and_the_audit_records_the_self_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(documentId);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Approved);
        audit.Reason.ShouldBe(FinancialReason.InstructionApproved);
        audit.ActorId.ShouldBe("owner");
        audit.SelfApproved.ShouldBeTrue();
        audit.ActiveStaffCount.ShouldBe(1);
        scenario.StaffDirectory.Members.ShouldHaveSingleItem().SubjectId.ShouldBe("owner");
    }

    [Fact]
    public async Task With_two_active_staff_the_creator_cannot_approve_without_an_independent_review()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    [Fact]
    public async Task With_two_active_staff_an_accepted_review_by_the_other_member_lets_the_creator_approve()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var review = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = scenario.DocumentVersion(documentId), ChangesRequested = false };
        (await scenario.Workflow.Review(documentId, review, "reviewer", PaymentApplicationInputs.Key(), ct)).IsSuccess.ShouldBeTrue();
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Approved);
        audit.SelfApproved.ShouldBeTrue();
        audit.ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task With_two_active_staff_a_review_requesting_changes_does_not_unlock_the_creators_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var review = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = scenario.DocumentVersion(documentId), ChangesRequested = true };
        (await scenario.Workflow.Review(documentId, review, "reviewer", PaymentApplicationInputs.Key(), ct)).IsSuccess.ShouldBeTrue();
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }

    [Fact]
    public async Task With_two_active_staff_the_other_member_approves_directly_and_it_is_not_a_self_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1)));
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "reviewer", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var audit = scenario.Instructions.Audits[^1];
        audit.ActorId.ShouldBe("reviewer");
        audit.SelfApproved.ShouldBeFalse();
        audit.ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task Approval_against_a_stale_document_version_is_rejected_as_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = PaymentApplicationInputs.Change(scenario.DocumentVersion(documentId) + 1, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    [Fact]
    public async Task An_instruction_whose_recipient_account_was_retired_cannot_be_approved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        PaymentApplicationScenario.Retire(account);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }

    [Fact]
    public async Task Approval_without_an_authenticated_actor_is_rejected()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, " ", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.StaffDirectory.Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_already_approved_instruction_cannot_be_approved_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Approved).ShouldBe(1);
    }

    [Fact]
    public async Task Repeating_an_approval_with_the_same_key_replays_the_result_without_a_second_audit()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionApproved);
        var key = PaymentApplicationInputs.Key();
        var first = await scenario.Workflow.Change(documentId, input, "owner", key, PaymentInstructionAuditOperation.Approved, ct);

        // Act
        var replay = await scenario.Workflow.Change(documentId, input, "owner", key, PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        replay.IsSuccess.ShouldBeTrue();
        replay.Value.ShouldBe(documentId);
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Approved).ShouldBe(1);
    }

    [Fact]
    public async Task A_command_whose_target_no_longer_matches_the_stored_revision_is_rejected_as_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var target = await scenario.Target(documentId, ct) with
        {
            AccountId = Guid.CreateVersion7()
        };
        var command = new ApprovePaymentInstructionsCommand(target, scenario.Change(documentId, FinancialReasonDto.InstructionApproved), "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await new ApprovePaymentInstructionsCommandHandler(scenario.Workflow).Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }

    [Fact]
    public async Task A_command_for_a_revision_that_no_longer_exists_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), scenario.BookingId, Guid.CreateVersion7(), 1);
        var input = PaymentApplicationInputs.Change(0, FinancialReasonDto.InstructionApproved);
        var command = new ApprovePaymentInstructionsCommand(target, input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await new ApprovePaymentInstructionsCommandHandler(scenario.Workflow).Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Instructions.Audits.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_directly_dispatched_command_still_requires_the_confirmed_reason()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = PaymentApplicationInputs.Change(scenario.DocumentVersion(documentId), FinancialReasonDto.InstructionApproved, confirmed: false);
        var command = new ApprovePaymentInstructionsCommand(await scenario.Target(documentId, ct), input, "owner", PaymentApplicationInputs.Key());

        // Act
        var result = await new ApprovePaymentInstructionsCommandHandler(scenario.Workflow).Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["confirmation"]);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
    }
}
