using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRenderAndFieldRejectionTests
{
    [Fact]
    public async Task Finalizing_a_document_whose_rendered_artifact_exceeds_the_limit_is_rejected_without_sealing()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentFieldDraftTestData.CreateApproved(
            now, new string('x', DocumentLimits.MaxFinalizedArtifactBytes + 1), DocumentPrivacyClassification.Operational);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new FinalizeDocumentCommandHandler(history, store, unitOfWork, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(document.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.ArtifactContentTooLarge());
        document.Status.ShouldBe(DocumentStatus.Approved);
        document.HasAvailableFinalizedArtifact.ShouldBeFalse();
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        history.Entries.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public void A_sensitive_personal_data_field_is_rendered_into_the_artifact()
    {
        // Arrange
        var document = DocumentFieldDraftTestData.CreateApproved(
            TimeProvider.System.GetUtcNow().UtcDateTime, "Synthetic dietary note", DocumentPrivacyClassification.SensitivePersonalData);

        // Act
        var result = DocumentArtifactRenderer.Render(document, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var html = Encoding.UTF8.GetString(result.Value);
        html.ShouldContain("Traveler note", StringComparison.Ordinal);
        html.ShouldContain("Synthetic dietary note", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Updating_a_field_of_a_finalized_or_voided_document_is_a_state_conflict(bool voided)
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow().UtcDateTime;
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        document.Finalize("artifact"u8.ToArray(), now, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        if (voided)
        {
            document.Void(DocumentVoidReason.AdministrativeVoid, now).IsSuccess.ShouldBeTrue();
        }

        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateDocumentFieldCommandHandler(store, unitOfWork, TimeProvider.System);
        var command = new UpdateDocumentFieldCommand(document.Id, "greeting", "Dear traveler", DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        document.Fields.Where(field => field.FieldId == "greeting").ShouldHaveSingleItem().RenderedValue.ShouldBe("Dear customer");
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task Updating_a_field_the_document_does_not_have_is_a_validation_rejection()
    {
        // Arrange
        var document = DocumentDraftTestData.Create(TimeProvider.System.GetUtcNow().UtcDateTime);
        var store = new FakeDocumentStore();
        store.Documents.Add(document.Id, document);
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateDocumentFieldCommandHandler(store, unitOfWork, TimeProvider.System);
        var command = new UpdateDocumentFieldCommand(document.Id, "unknown-field", "ZZZ999", DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldNotBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        document.Status.ShouldBe(DocumentStatus.DraftGenerated);
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }
}
