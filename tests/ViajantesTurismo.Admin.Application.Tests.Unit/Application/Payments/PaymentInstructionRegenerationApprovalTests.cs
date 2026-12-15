using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Staff;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Approving a regenerated instruction is one decision that also acknowledges the changes it carries.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionRegenerationApprovalTests
{
    [Fact]
    public async Task A_sole_admin_approves_a_regenerated_instruction_and_the_acknowledgement_is_attributed_to_the_same_actor()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(), ct);
        var scenario = instruction.Scenario;
        scenario.Document(instruction.Fresh).GetFacts(instruction.Fresh).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();

        // Act
        var result = await scenario.Workflow.Change(instruction.Fresh, scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(instruction.Fresh).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        scenario.Document(instruction.Fresh).GetFacts(instruction.Fresh).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        var acknowledged = scenario.Documents.Acknowledgements.ShouldHaveSingleItem();
        var audit = scenario.Instructions.Audits[^1];
        acknowledged.ActorId.ShouldBe(audit.ActorId);
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Approved);
        audit.ActiveStaffCount.ShouldBe(1);
    }

    [Fact]
    public async Task Regenerating_twice_carries_the_changes_forward_and_one_approval_acknowledges_them()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(), ct);
        var scenario = instruction.Scenario;
        var third = await instruction.Regenerate(instruction.Fresh, ct);

        // Act
        var result = await scenario.Workflow.Change(third, scenario.Change(third, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(third).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        scenario.Document(third).GetFacts(third).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
    }

    [Fact]
    public async Task An_instruction_revision_without_pending_changes_is_approved_without_an_acknowledgement()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);

        // Act
        var result = await scenario.Workflow.Change(documentId, scenario.Change(documentId, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Documents.Acknowledgements.ShouldBeEmpty();
    }

    [Fact]
    public async Task With_two_active_members_the_creator_cannot_approve_a_regenerated_instruction_and_nothing_is_acknowledged()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1))), ct);
        var scenario = instruction.Scenario;

        // Act
        var result = await scenario.Workflow.Change(instruction.Fresh, scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Document(instruction.Fresh).GetFacts(instruction.Fresh).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        scenario.Documents.Acknowledgements.ShouldBeEmpty();
    }

    [Fact]
    public async Task With_two_active_members_an_accepted_review_by_another_member_lets_the_creator_approve_the_regenerated_instruction()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(PendingApprovalStaffingTestData.TwoMembers(PaymentScenario.Now.AddDays(-1))), ct);
        var scenario = instruction.Scenario;
        var review = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = scenario.DocumentVersion(instruction.Fresh), ChangesRequested = false };
        var reviewed = await scenario.Workflow.Review(instruction.Fresh, review, "reviewer", PaymentApplicationInputs.Key(), ct);

        // Act
        var approved = await scenario.Workflow.Change(instruction.Fresh, scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        reviewed.IsSuccess.ShouldBeTrue();
        approved.IsSuccess.ShouldBeTrue();
        scenario.Instructions.Audits[^1].ActiveStaffCount.ShouldBe(2);
    }

    [Fact]
    public async Task An_approval_refused_because_the_recipient_account_changed_acknowledges_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(), ct);
        var scenario = instruction.Scenario;
        PaymentApplicationScenario.Retire(instruction.Account);

        // Act
        var result = await scenario.Workflow.Change(instruction.Fresh, scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionApproved), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Document(instruction.Fresh).GetFacts(instruction.Fresh).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        scenario.Documents.Acknowledgements.ShouldBeEmpty();
    }

    [Fact]
    public async Task Repeating_the_same_approval_answers_from_the_first_and_acknowledges_once()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(), ct);
        var scenario = instruction.Scenario;
        var input = scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionApproved);
        var key = PaymentApplicationInputs.Key();
        var first = await scenario.Workflow.Change(instruction.Fresh, input, "owner", key, PaymentInstructionAuditOperation.Approved, ct);

        // Act
        var repeated = await scenario.Workflow.Change(instruction.Fresh, input, "owner", key, PaymentInstructionAuditOperation.Approved, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        repeated.IsSuccess.ShouldBeTrue();
        scenario.Documents.Acknowledgements.ShouldHaveSingleItem();
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Approved).ShouldBe(1);
    }

    [Fact]
    public async Task A_regenerated_instruction_is_finalized_after_its_approval()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var instruction = await RegeneratedInstruction.Create(new PaymentApplicationScenario(), ct);
        var scenario = instruction.Scenario;
        await scenario.Approve(instruction.Fresh, "owner", ct);

        // Act
        var result = await scenario.Workflow.Change(instruction.Fresh, scenario.Change(instruction.Fresh, FinancialReasonDto.InstructionFinalized), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(instruction.Fresh).Status.ShouldBe(DocumentLifecycleStatus.Finalized);
    }
}
