using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class GetFinalizedDocumentArtifactHandlerTests
{
    [Fact]
    public async Task Handle_returns_the_sealed_artifact_for_a_finalized_document()
    {
        // Arrange
        var now = TimeProvider.System.GetUtcNow();
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, now).IsSuccess.ShouldBeTrue();
        document.Finalize(revision.Id, "artifact"u8.ToArray(), now).IsSuccess.ShouldBeTrue();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new GetFinalizedDocumentArtifactHandler(store);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(revision.Id), CancellationToken.None);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.DocumentId.ShouldBe(revision.Id);
        result.Value.BookingId.ShouldBe(document.BookingId);
        result.Value.Revision.ShouldBe(revision.Number);
        result.Value.Content.Span.SequenceEqual("artifact"u8).ShouldBeTrue();
        result.Value.FileName.ShouldBe(revision.Artifact.ShouldNotBeNull().Name);
    }

    [Fact]
    public async Task Handle_rejects_an_unfinalized_document_without_an_artifact()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow());
        var revision = document.Latest();
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new GetFinalizedDocumentArtifactHandler(store);

        // Act
        var result = await handler.Handle(new GetFinalizedDocumentArtifactQuery(revision.Id), CancellationToken.None);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }
}
