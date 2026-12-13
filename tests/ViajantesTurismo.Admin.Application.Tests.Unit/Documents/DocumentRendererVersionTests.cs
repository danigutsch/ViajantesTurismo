using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Protects the rule that every sealed artifact names the renderer that produced it.</summary>
public sealed class DocumentRendererVersionTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void A_revision_cannot_be_finalized_without_a_renderer_version(string rendererVersion)
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        var now = DocumentFinalizationTestData.FinalizedAt.UtcDateTime;
        var context = DocumentAuditTestData.CreateContext();
        lineage.BeginReview(revision.Id, now, context).IsSuccess.ShouldBeTrue();
        lineage.Approve(revision.Id, now, context).IsSuccess.ShouldBeTrue();

        // Act
        Action finalize = () => _ = lineage.Finalize(revision.Id, DocumentFinalizationTestData.Artifact, now, context, rendererVersion);

        // Assert
        finalize.ShouldThrow<ArgumentException>();
        revision.FinalizedAt.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void An_artifact_cannot_be_rendered_again_without_a_renderer_version(string rendererVersion)
    {
        // Act
        Action create = () => _ = new RenderedDocumentArtifact(DocumentFinalizationTestData.Artifact, rendererVersion);

        // Assert
        create.ShouldThrow<ArgumentException>();
    }

    [Fact]
    public void A_finalized_revision_records_its_renderer_version()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        DocumentFinalizationTestData.Finalize(lineage, revision.Id, DocumentFinalizationTestData.Artifact);

        // Assert
        revision.FinalizedArtifactRendererVersion.ShouldBe(TestRenderer.Version);
    }
}
