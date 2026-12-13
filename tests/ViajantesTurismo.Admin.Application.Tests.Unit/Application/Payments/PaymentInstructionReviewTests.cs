using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Application.Tests.Unit.Infrastructure;
using ViajantesTurismo.Admin.Application.Tests.Unit.PaymentAccounts;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;

/// <summary>Protects independent instruction reviews: only another person may review, and a review never changes the revision itself.</summary>
[Trait(TestTraitNames.CategoryName, TestTraits.CoreBehaviorCategory)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.PaymentsCapability)]
public sealed class PaymentInstructionReviewTests
{
    [Theory]
    [InlineData(false, PaymentInstructionAuditOperation.ReviewAccepted, FinancialReason.ReviewAccepted)]
    [InlineData(true, PaymentInstructionAuditOperation.ReviewChangesRequested, FinancialReason.ReviewChangesRequested)]
    public async Task An_independent_reviewer_records_a_revision_bound_review_without_changing_the_instruction_status(
        bool changesRequested, PaymentInstructionAuditOperation expectedOperation, FinancialReason expectedReason)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var version = scenario.DocumentVersion(documentId);
        var input = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = version, ChangesRequested = changesRequested };

        // Act
        var result = await scenario.Workflow.Review(documentId, input, "reviewer", PaymentApplicationInputs.Key(), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(documentId);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(expectedOperation);
        audit.Reason.ShouldBe(expectedReason);
        audit.ActorId.ShouldBe("reviewer");
        audit.Revision.ShouldBe(1);
        audit.OccurredAt.ShouldBe(PaymentScenario.Now);
        audit.SelfApproved.ShouldBeFalse();
        scenario.Revision(documentId).Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.DocumentVersion(documentId).ShouldBe(version + 1);
    }

    [Fact]
    public async Task The_creator_cannot_review_their_own_instruction()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = scenario.DocumentVersion(documentId), ChangesRequested = false };

        // Act
        var result = await scenario.Workflow.Review(documentId, input, "owner", PaymentApplicationInputs.Key(), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe(["independentReviewer"]);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    [Fact]
    public async Task A_review_against_a_stale_document_version_is_rejected_as_changed()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var input = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = scenario.DocumentVersion(documentId) + 1, ChangesRequested = false };

        // Act
        var result = await scenario.Workflow.Review(documentId, input, "reviewer", PaymentApplicationInputs.Key(), ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        scenario.Instructions.Audits.ShouldHaveSingleItem().Operation.ShouldBe(PaymentInstructionAuditOperation.Generated);
    }

    [Fact]
    public async Task Reviewing_an_unknown_instruction_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var input = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = 0, ChangesRequested = false };

        // Act
        var result = await scenario.Workflow.Review(Guid.CreateVersion7(), input, "reviewer", PaymentApplicationInputs.Key(), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Sender.Sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_review_command_for_a_revision_that_no_longer_exists_is_not_found()
    {
        // Arrange
        var scenario = new PaymentApplicationScenario();
        var target = new PaymentInstructionTarget(Guid.CreateVersion7(), scenario.BookingId, Guid.CreateVersion7(), 1);
        var input = new ReviewPaymentInstructionsDto { ExpectedDocumentVersion = 0, ChangesRequested = false };
        var command = new ReviewPaymentInstructionsCommand(target, input, "reviewer", PaymentApplicationInputs.Key());

        // Act
        var result = await new ReviewPaymentInstructionsCommandHandler(scenario.Workflow).Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        scenario.Instructions.Audits.ShouldBeEmpty();
    }
}
