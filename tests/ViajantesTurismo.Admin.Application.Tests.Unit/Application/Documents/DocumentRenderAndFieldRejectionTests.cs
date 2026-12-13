using SharedKernel.DocumentRendering;
using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.DocumentWorkflow;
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
        var now = TimeProvider.System.GetUtcNow();
        var document = DocumentFieldDraftTestData.CreateApproved(
            now, new string('x', DocumentLimits.MaxFinalizedArtifactBytes + 1), DocumentPrivacyClassification.Operational);
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var history = new FakeDocumentDispositionHistoryStore();
        var handler = new FinalizeDocumentCommandHandler(history, store, TimeProvider.System, new FakeDocumentSourceVersionReader());
        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.ArtifactContentTooLarge());
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        revision.IsFinalized.ShouldBeFalse();
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        history.Entries.ShouldBeEmpty();
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public void A_sensitive_personal_data_field_is_rendered_into_the_artifact()
    {
        // Arrange
        var document = DocumentFieldDraftTestData.CreateApproved(
            TimeProvider.System.GetUtcNow(), "Synthetic dietary note", DocumentPrivacyClassification.SensitivePersonalData);

        // Act
        var result = DocumentArtifactRenderer.Render(document.Latest().Content, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var html = Encoding.UTF8.GetString(result.Value.Content);
        html.ShouldContain("Traveler note", StringComparison.Ordinal);
        html.ShouldContain("Synthetic dietary note", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Updating_a_field_of_a_finalized_or_voided_document_is_a_state_conflict(bool voided)
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        if (voided)
        {
            document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        }

        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new UpdateDocumentFieldCommandHandler(store, TimeProvider.System);
        var command = new UpdateDocumentFieldCommand(revision.Id, "greeting", "Dear traveler", DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Dear customer");
        store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Updating_a_field_the_document_does_not_have_is_a_validation_rejection()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new UpdateDocumentFieldCommandHandler(store, TimeProvider.System);
        var command = new UpdateDocumentFieldCommand(revision.Id, "unknown-field", "ZZZ999", DocumentAuditTestData.CreateContext());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldNotBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        store.SaveCount.ShouldBe(0);
    }
}
