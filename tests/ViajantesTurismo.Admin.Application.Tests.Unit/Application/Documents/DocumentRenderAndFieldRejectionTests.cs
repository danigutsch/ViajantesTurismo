using SharedKernel.DocumentRendering;
using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.DocumentWorkflow;
using System.Text;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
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
        var scenario = DocumentRevisionScenario.Holding(document, revision);
        var command = new FinalizeDocumentCommand(revision.Id, DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.FinalizeHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.ArtifactContentTooLarge());
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        revision.IsFinalized.ShouldBeFalse();
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
        scenario.History.Entries.ShouldBeEmpty();
        scenario.Store.SaveCount.ShouldBe(0);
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
        var scenario = voided ? DocumentRevisionScenario.Voided() : DocumentRevisionScenario.Finalized();
        var command = new UpdateDocumentFieldCommand(scenario.Revision.Id, "greeting", "Dear traveler", DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.UpdateFieldHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.StateConflict);
        scenario.Revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Dear customer");
        scenario.Store.SaveCount.ShouldBe(0);
    }

    [Fact]
    public async Task Updating_a_field_the_document_does_not_have_is_a_validation_rejection()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();
        var command = new UpdateDocumentFieldCommand(scenario.Revision.Id, "unknown-field", "ZZZ999", DocumentAuditTestData.CreateContext());

        // Act
        var result = await scenario.UpdateFieldHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldNotBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldRecord(DocumentAuditReasonCode.ValidationRejected);
        scenario.Revision.Status.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        scenario.Store.SaveCount.ShouldBe(0);
    }
}
