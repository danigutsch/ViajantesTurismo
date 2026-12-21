using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class GetFinalizedDocumentArtifactHandlerTests
{
    [Fact]
    public async Task Handle_returns_the_sealed_artifact_for_a_finalized_document()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Finalized();

        // Act
        var result = await scenario.DownloadHandler.Handle(new GetFinalizedDocumentArtifactQuery(scenario.Revision.Id), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.DocumentId.ShouldBe(scenario.Revision.Id);
        result.Value.BookingId.ShouldBe(scenario.Document.BookingId);
        result.Value.Revision.ShouldBe(scenario.Revision.Number);
        result.Value.Content.Span.SequenceEqual("artifact"u8).ShouldBeTrue();
        result.Value.FileName.ShouldBe(scenario.Revision.Artifact.ShouldNotBeNull().Name);
    }

    [Fact]
    public async Task Handle_rejects_an_unfinalized_document_without_an_artifact()
    {
        // Arrange
        var scenario = DocumentRevisionScenario.Draft();

        // Act
        var result = await scenario.DownloadHandler.Handle(new GetFinalizedDocumentArtifactQuery(scenario.Revision.Id), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }
}
