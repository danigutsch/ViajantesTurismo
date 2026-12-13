using SharedKernel.Idempotency;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Payments;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Payments;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Payments;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Payment instructions carry bank details, so the ordinary document lifecycle must not move them.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class PaymentInstructionDocumentLifecycleGuardTests
{
    [Fact]
    public async Task BeginReview_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var statusBefore = scenario.Document(documentId).Status;
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;
        var handler = new BeginDocumentReviewCommandHandler(scenario.Documents, scenario.UnitOfWork, scenario.Clock);
        var command = new BeginDocumentReviewCommand(documentId, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.ShouldBe(FinancialErrors.Invalid("paymentInstructionLifecycle"));
        command.AuditOperation.ShouldBe(DocumentAuditOperation.BeginReview);
        scenario.Document(documentId).Status.ShouldBe(statusBefore);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task RequestChanges_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var statusBefore = scenario.Document(documentId).Status;
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;
        var handler = new RequestDocumentChangesCommandHandler(scenario.Documents, scenario.UnitOfWork, scenario.Clock);
        var command = new RequestDocumentChangesCommand(documentId, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.ShouldBe(FinancialErrors.Invalid("paymentInstructionLifecycle"));
        command.AuditOperation.ShouldBe(DocumentAuditOperation.RequestChanges);
        scenario.Document(documentId).Status.ShouldBe(statusBefore);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Approve_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var statusBefore = scenario.Document(documentId).Status;
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;
        var handler = new ApproveDocumentCommandHandler(
            scenario.Documents, scenario.UnitOfWork, scenario.Clock, new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new ApproveDocumentCommand(documentId, DocumentAuditTestData.CreateContext()), ct);

        // Assert
        result.ShouldBe(FinancialErrors.Invalid("paymentInstructionLifecycle"));
        scenario.Document(documentId).Status.ShouldBe(statusBefore);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Finalize_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var statusBefore = scenario.Document(documentId).Status;
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;
        var handler = new FinalizeDocumentCommandHandler(
            new FakeDocumentDispositionHistoryStore(), scenario.Documents, scenario.UnitOfWork, scenario.Clock,
            new FakeDocumentSourceVersionReader());

        // Act
        var result = await handler.Handle(new FinalizeDocumentCommand(documentId, DocumentAuditTestData.CreateContext()), ct);

        // Assert
        result.ShouldBe(FinancialErrors.Invalid("paymentInstructionLifecycle"));
        scenario.Document(documentId).Status.ShouldBe(statusBefore);
        scenario.Document(documentId).HasAvailableFinalizedArtifact.ShouldBeFalse();
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Void_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var savesBefore = scenario.UnitOfWork.SaveEntitiesCallCount;
        var handler = new VoidDocumentCommandHandler(
            new FakeDocumentDispositionHistoryStore(), scenario.Documents, scenario.UnitOfWork, scenario.Clock);
        var command = new VoidDocumentCommand(documentId, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.ShouldBe(FinancialErrors.Invalid("paymentInstructionLifecycle"));
        scenario.Document(documentId).Status.ShouldBe(DocumentStatus.Finalized);
        scenario.UnitOfWork.SaveEntitiesCallCount.ShouldBe(savesBefore);
    }

    [Fact]
    public async Task Regenerate_leaves_payment_instructions_to_the_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        var revisionsBefore = scenario.Lineage(documentId).Revisions.Count;
        var handler = new RegenerateDocumentDraftCommandHandler(
            scenario.Documents,
            new FakeQueryService(null),
            scenario.Tours,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            scenario.Clock,
            DocumentIdempotencyTestData.Create(new FakeUnitOfWork()));
        var command = new RegenerateDocumentDraftCommand(
            documentId,
            scenario.Document(documentId).TemplateId,
            scenario.Document(documentId).TemplateVersion,
            DocumentAuditTestData.CreateContext(),
            IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.ErrorDetails.ShouldBe(FinancialErrors.Invalid("paymentInstructionRegeneration").ErrorDetails);
        command.AuditOperation.ShouldBe(DocumentAuditOperation.Regenerate);
        scenario.Lineage(documentId).Revisions.Count.ShouldBe(revisionsBefore);
    }

    [Fact]
    public async Task Download_without_the_payment_workflow_never_releases_payment_instructions()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var handler = new GetFinalizedDocumentArtifactHandler(scenario.Documents);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(documentId, "owner"), ct);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentErrors.FinalizedArtifactNotAvailable().ErrorDetails);
    }

    [Fact]
    public async Task Download_of_payment_instructions_goes_through_the_audited_payment_workflow()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = new PaymentApplicationScenario();
        var documentId = await scenario.GenerateEuroInstruction(ct);
        await scenario.ApproveAndFinalize(documentId, ct);
        var handler = new GetFinalizedDocumentArtifactHandler(scenario.Documents, scenario.Workflow);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(documentId, "owner"), ct);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.DocumentId.ShouldBe(documentId);
        var audit = scenario.Instructions.Audits[^1];
        audit.Operation.ShouldBe(PaymentInstructionAuditOperation.Downloaded);
        audit.ActorId.ShouldBe("owner");
    }
}
