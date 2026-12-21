using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentHandlerRaceTests
{
    [Fact]
    public async Task Download_is_unavailable_when_the_sealed_content_is_missing_for_a_finalized_document()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();
        var store = new ArtifactlessDocumentStore(scenario.Store);
        var handler = new GetFinalizedDocumentArtifactHandler(store);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(scenario.Revision.Id), TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.FinalizedArtifactNotAvailable().ConvertError<FinalizedDocumentArtifact>());
        store.ContentReadCount.ShouldBe(1);
    }

    [Fact]
    public async Task Regenerating_a_revision_that_was_already_replaced_is_rejected_and_adds_no_third_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = DocumentSourceScenario.WithBooking();
        var document = scenario.AddDraftDocument();
        var replaced = document.Latest();
        var first = await scenario.RegenerateHandler.Handle(
            new RegenerateDocumentDraftCommand(replaced.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), ct);
        scenario.Idempotency = DocumentIdempotencyTestData.Create();
        var again = new RegenerateDocumentDraftCommand(replaced.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(again, ct);

        // Assert
        first.IsSuccess.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        var rejection = again.TakeRejectionAudit().ShouldNotBeNull();
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        rejection.DocumentId.ShouldBe(replaced.Id);
        document.Lineage.Revisions.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Regenerating_a_booking_document_without_a_branding_projection_is_unavailable_and_keeps_the_revision()
    {
        // Arrange
        var scenario = DocumentSourceScenario.WithBooking();
        var revision = scenario.AddDraftDocument().Latest();
        scenario.Branding = DocumentBrandingTestData.Projection(null);
        var command = new RegenerateDocumentDraftCommand(revision.Id, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await scenario.RegenerateHandler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Unavailable);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.BrandingUnavailable);
        scenario.Store.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
        scenario.Store.SaveCount.ShouldBe(0);
    }
}
