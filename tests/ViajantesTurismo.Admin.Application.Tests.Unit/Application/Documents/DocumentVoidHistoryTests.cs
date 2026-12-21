using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Documents.Holds;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentVoidHistoryTests
{
    [Fact]
    public async Task A_void_records_the_revision_its_lineage_the_reason_and_the_time()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();

        // Act
        var result = await scenario.VoidHandler.Handle(
            new VoidDocumentCommand(scenario.Revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var entry = scenario.History.Entries.ShouldHaveSingleItem();
        entry.Kind.ShouldBe(DocumentDispositionKind.RevisionVoided);
        entry.TargetId.ShouldBe(scenario.Revision.Id);
        entry.DocumentLineageId.ShouldBe(scenario.Document.Id);
        entry.ReasonCode.ShouldBe("AdministrativeVoid");
        entry.OccurredAt.ShouldBe(scenario.Revision.UpdatedAt);
        entry.ActorId.ShouldBeNull();
        entry.ContentSha256.ShouldBeNull();
    }

    [Fact]
    public async Task A_refused_void_records_nothing()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();

        // Act
        var result = await scenario.VoidHandler.Handle(
            new VoidDocumentCommand(scenario.Revision.Id, DocumentVoidReason.AdministrativeVoid, DocumentAuditTestData.CreateContext()),
            TestContext.Current.CancellationToken);

        // Assert
        result.IsFailure.ShouldBeTrue();
        scenario.History.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_voided_cannot_form_a_void_entry()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        Action record = () => DocumentDispositionHistoryRecords.Voided(document, document.Latest().Id);

        // Act
        var exception = record.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("A voided revision could not form its disposition history entry.");
    }
}
