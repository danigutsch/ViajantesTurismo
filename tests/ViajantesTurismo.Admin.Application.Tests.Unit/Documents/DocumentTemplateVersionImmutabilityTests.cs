using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTemplateVersionImmutabilityTests
{
    [Fact]
    public void Approving_a_new_template_version_leaves_a_finalized_revision_and_its_artifact_unchanged()
    {
        // Arrange
        var now = new DateTime(2026, 7, 21, 0, 0, 0, DateTimeKind.Utc);
        var auditContext = DocumentAuditTestData.CreateContext();
        var lineage = DocumentLineageTestData.Create(now: now);
        var finalized = lineage.Revisions[0];
        byte[] artifact = [1, 2, 3, 4];
        lineage.BeginReview(finalized.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Approve(finalized.Id, now, auditContext).IsSuccess.ShouldBeTrue();
        lineage.Finalize(finalized.Id, artifact, now, auditContext, TestRenderer.Version).IsSuccess.ShouldBeTrue();
        var registryAfterBump = DocumentTemplateTestData.Registry(
            ("1", DocumentTemplateApprovalState.Retired),
            ("2", DocumentTemplateApprovalState.Approved));

        // Act
        var edit = lineage.UpdateField(finalized.Id, "greeting", "Changed", now, auditContext);
        var replacement = lineage.CreateRevision(finalized.Id, DocumentLineageTestData.CreateContent("2"), now, auditContext);

        // Assert
        edit.Status.ShouldBe(ResultStatus.Conflict);
        finalized.Status.ShouldBe(DocumentStatus.Finalized);
        finalized.TemplateVersion.ShouldBe("1");
        finalized.CopyFinalizedArtifactContent().ShouldNotBeNull().ToArray().ShouldBe(artifact);
        replacement.IsSuccess.ShouldBeTrue();
        replacement.Value.TemplateVersion.ShouldBe("2");
        replacement.Value.ManualReviewReasons.HasFlag(DocumentManualReviewReasons.TemplateChanged).ShouldBeTrue();
        lineage.EnsureTemplateIsCurrent(replacement.Value.Id, registryAfterBump).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_draft_from_a_retired_template_version_cannot_be_approved_or_finalized_until_regenerated()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var draft = lineage.Revisions[0];
        var registryAfterBump = DocumentTemplateTestData.Registry(
            ("1", DocumentTemplateApprovalState.Retired),
            ("2", DocumentTemplateApprovalState.Approved));

        // Act
        var result = lineage.EnsureTemplateIsCurrent(draft.Id, registryAfterBump);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails?.Detail);
        lineage.EnsureTemplateIsCurrent(draft.Id).IsSuccess.ShouldBeTrue();
    }
}
