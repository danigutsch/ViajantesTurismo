using SharedKernel.DocumentWorkflow;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects finalization, approval withdrawal and voiding of instruction revisions and the disposition history they leave.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionFinalizationTests
{
    [Fact]
    public async Task An_approved_instruction_is_finalized_into_an_artifact_that_states_the_frozen_terms()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var document = scenario.Revision(documentId);
        document.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        var snapshot = await scenario.Snapshot(documentId, ct);
        snapshot.FinalizedAt.ShouldBe(PaymentScenario.Now);
        var content = await scenario.Documents.ReadFinalizedArtifactContent(documentId, ct);
        var html = Encoding.UTF8.GetString(content.ShouldNotBeNull().Span);
        html.ShouldContain(snapshot.Terms.Reference, StringComparison.Ordinal);
        html.ShouldContain("100.00 EUR", StringComparison.Ordinal);
        html.ShouldContain("DE89370400440532013000", StringComparison.Ordinal);
        html.ShouldContain("COBADEFFXXX", StringComparison.Ordinal);
        html.ShouldContain("Installment due 2030-01-10", StringComparison.Ordinal);
        var entry = scenario.DispositionHistory.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionFinalized);
        entry.TargetId.ShouldBe(documentId);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Finalized);
        audit.Reason.ShouldBe(FinancialReason.InstructionFinalized);
        audit.SelfApproved.ShouldBeFalse();
    }

    [Fact]
    public async Task An_instruction_cannot_be_finalized_before_it_is_approved()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_instruction_whose_approval_was_withdrawn_cannot_be_finalized()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);
        var withdrawn = await scenario.Workflow.Change(documentId, scenario.Change(documentId, FinancialReasonDto.ApprovalWithdrawn), "owner",
            PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.ApprovalWithdrawn, ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        withdrawn.IsSuccess.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).IsFinalized.ShouldBeFalse();
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_approved_instruction_cannot_be_finalized_after_its_recipient_account_is_retired()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        await scenario.Approve(documentId, "owner", ct);
        PaymentApplicationScenario.Retire(account);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Approved);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_finalized_instruction_cannot_be_finalized_again()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionFinalized);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Finalized, ct);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.DispositionHistory.Entries.ShouldHaveSingleItem();
        scenario.Instructions.Audits.Count(audit => audit.Operation == PaymentInstructionAuditOperation.Finalized).ShouldBe(1);
    }

    [Fact]
    public async Task Withdrawing_the_approval_of_an_unfinalized_instruction_returns_it_for_changes_without_a_void_record()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.Approve(documentId, "owner", ct);
        var input = scenario.Change(documentId, FinancialReasonDto.ApprovalWithdrawn);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.ApprovalWithdrawn, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.ChangesRequested);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.ApprovalWithdrawn);
        audit.Reason.ShouldBe(FinancialReason.ApprovalWithdrawn);
        audit.ActiveStaffCount.ShouldBeNull();
    }

    [Fact]
    public async Task Withdrawing_the_approval_of_a_finalized_instruction_voids_it_and_records_the_void()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var account = scenario.AddVerifiedAccount();
        var documentId = await scenario.GenerateInstruction(account, scenario.Payments.ApproveSchedule(), quoteId: null, ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        PaymentApplicationScenario.Retire(account);
        var input = scenario.Change(documentId, FinancialReasonDto.ApprovalWithdrawn);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.ApprovalWithdrawn, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Voided);
        scenario.DispositionHistory.Entries.Select(entry => entry.Kind).ShouldBe([DocumentDispositionKind.RevisionFinalized, DocumentDispositionKind.RevisionVoided]);
        scenario.Instructions.Audits[^1].Operation.ShouldBe(PaymentInstructionAuditOperation.ApprovalWithdrawn);
    }

    [Fact]
    public async Task Voiding_a_finalized_instruction_retires_it_and_records_the_void()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionVoided);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Voided, ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.Voided);
        var voided = scenario.DispositionHistory.Entries[^1];
        voided.Kind.ShouldBe(DocumentDispositionKind.RevisionVoided);
        voided.TargetId.ShouldBe(documentId);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Voided);
        audit.Reason.ShouldBe(FinancialReason.InstructionVoided);
    }

    [Fact]
    public async Task A_draft_instruction_that_was_never_finalized_cannot_be_voided()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = scenario.Change(documentId, FinancialReasonDto.InstructionVoided);

        // Act
        var result = await scenario.Workflow.Change(documentId, input, "owner", PaymentApplicationInputs.Key(), PaymentInstructionAuditOperation.Voided, ct);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.DispositionHistory.Entries.ShouldBeEmpty();
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }
}
