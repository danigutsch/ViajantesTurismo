using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTemplateVersionImmutabilityTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 21, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Approving_a_new_template_version_leaves_a_finalized_revision_and_its_artifact_unchanged()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var finalized = document.Latest();
        byte[] artifact = [1, 2, 3, 4];
        document.Finalized(finalized.Id, artifact, Now);

        // Act
        var edit = document.EditField(finalized.Id, "greeting", "Changed", Now, DocumentAuditTestData.CreateContext());
        var replacement = document.Regenerated(finalized.Id, Now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2"));

        // Assert
        edit.Status.ShouldBe(ResultStatus.Conflict);
        finalized.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        finalized.Origin.TemplateVersion.ShouldBe("1");
        document.GetFacts(finalized.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(artifact);
        replacement.Origin.TemplateVersion.ShouldBe("2");
        DocumentTemplateTestData.BumpedRegistry.IsCurrent("tour-service-contract", "1").ShouldBeFalse();
        DocumentTemplateTestData.BumpedRegistry.Find("tour-service-contract", "1").ShouldNotBeNull();
    }

    [Fact]
    public void A_draft_from_a_retired_template_version_cannot_be_approved_or_finalized_until_regenerated()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var draft = document.Latest();
        document.BeginReview(draft.Id, Now).IsSuccess.ShouldBeTrue();
        var bumped = draft.Origin with
        {
            TemplateVersion = "2"
        };
        var artifact = new RenderedDocumentArtifact([1], TestRenderer.Version);

        // Act
        var approval = document.Approve(draft.Id, bumped, Now, DocumentAuditTestData.CreateContext());
        document.Approve(draft.Id, Now).IsSuccess.ShouldBeTrue();
        var finalization = document.Finalize(draft.Id, artifact, bumped, Now, DocumentAuditTestData.CreateContext());

        // Assert
        approval.Status.ShouldBe(ResultStatus.Conflict);
        finalization.Status.ShouldBe(ResultStatus.Conflict);
        draft.Status.ShouldBe(DocumentLifecycleStatus.Approved);
    }
}
