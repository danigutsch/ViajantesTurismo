using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Protects the artifact a travel document keeps and the reasons it can be voided for.</summary>
[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentFinalizationTests
{
    private const int MaxArtifactBytes = 1024 * 1024;

    private static readonly DateTimeOffset Now = new(2026, 7, 11, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Finalizing_keeps_a_copy_of_the_artifact_with_its_provenance_and_the_captured_branding()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);
        var artifact = "<html>Viajantes Turismo</html>"u8.ToArray();
        var digest = DocumentArtifactDigest.ComputeSha256(artifact);

        // Act
        var result = document.Finalize(revision.Id, artifact, Now);
        artifact[0] = 0;

        // Assert
        result.IsSuccess.ShouldBeTrue();
        (revision.Status, revision.FinalizedAt, revision.RetentionExpiresAt).ShouldBe((DocumentLifecycleStatus.Finalized, Now, null));
        revision.Content.Branding.ShouldBe(TravelDocumentBuilder.Branding);
        var sealedArtifact = revision.Artifact.ShouldNotBeNull();
        (sealedArtifact.Name, sealedArtifact.Length, sealedArtifact.Sha256, sealedArtifact.MediaType, sealedArtifact.RendererVersion)
            .ShouldBe(($"document-{revision.Id:N}-r1.html", artifact.Length, digest, "text/html; charset=utf-8", TestRenderer.Version));
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull().Span[0].ShouldBe((byte)'<');
    }

    [Fact]
    public void A_finalized_artifact_is_pending_with_independent_bytes_until_persistence_stores_it()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);
        document.Finalize(revision.Id, "<html>sealed</html>"u8.ToArray(), Now).IsSuccess.ShouldBeTrue();

        // Act
        var pending = document.PendingArtifacts();
        var handedOut = pending.ShouldHaveSingleItem().Content.ToArray();
        handedOut[0] = 0;
        var again = document.PendingArtifacts().ShouldHaveSingleItem();

        // Assert
        again.RevisionId.ShouldBe(revision.Id);
        again.Content.ToArray().ShouldBe("<html>sealed</html>"u8.ToArray());
    }

    [Fact]
    public void Nothing_is_pending_before_finalizing_or_after_persistence_stored_the_artifact()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);
        var beforeFinalizing = document.PendingArtifacts();
        document.Finalize(revision.Id, "<html>sealed</html>"u8.ToArray(), Now).IsSuccess.ShouldBeTrue();

        // Act
        document.ArtifactsStored();

        // Assert
        beforeFinalizing.ShouldBeEmpty();
        document.PendingArtifacts().ShouldBeEmpty();
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().ShouldBeNull();
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(MaxArtifactBytes, true)]
    [InlineData(MaxArtifactBytes + 1, false)]
    public void An_artifact_holds_between_one_byte_and_one_mebibyte(int length, bool accepted)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);

        // Act
        var result = document.Finalize(revision.Id, new byte[length], Now);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
        result.Status.ShouldBe(accepted ? ResultStatus.Ok : ResultStatus.Invalid);
        revision.Status.ShouldBe(accepted ? DocumentLifecycleStatus.Finalized : DocumentLifecycleStatus.Approved);
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().HasValue.ShouldBe(accepted);
    }

    [Fact]
    public void Only_an_approved_revision_with_its_current_source_can_be_finalized()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        var artifact = new RenderedDocumentArtifact("artifact"u8.ToArray(), TestRenderer.Version);
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var draft = document.Finalize(revision.Id, artifact, revision.Origin, Now, context);
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var inReview = document.Finalize(revision.Id, artifact, revision.Origin, Now, context);
        document.Approve(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var changedSource = document.Finalize(revision.Id, artifact, revision.Origin with
        {
            SourceVersion = "CHANGED"
        }, Now, context);
        var unknownRevision = document.Finalize(Guid.CreateVersion7(), artifact, revision.Origin, Now, context);

        // Assert
        draft.Status.ShouldBe(ResultStatus.Conflict);
        inReview.Status.ShouldBe(ResultStatus.Conflict);
        changedSource.Status.ShouldBe(ResultStatus.Conflict);
        unknownRevision.Status.ShouldBe(ResultStatus.NotFound);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().HasValue.ShouldBeFalse();
    }

    [Fact]
    public void An_issued_document_stays_current_until_its_replacement_is_finalized()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var older = document.Latest();
        document.Finalized(older.Id, "older"u8.ToArray(), Now);
        var newer = document.Regenerated(older.Id, Now);
        var statusWhileDrafted = older.Status;

        // Act
        document.Finalized(newer.Id, "newer"u8.ToArray(), Now);

        // Assert
        statusWhileDrafted.ShouldBe(DocumentLifecycleStatus.Finalized);
        older.Status.ShouldBe(DocumentLifecycleStatus.Superseded);
        newer.Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        older.RetentionExpiresAt.ShouldBeNull();
        document.GetFacts(older.Id).ShouldNotBeNull().CopyArtifactContent().HasValue.ShouldBeTrue();
    }

    [Fact]
    public void An_older_revision_cannot_be_finalized_after_a_newer_one_was_finalized_and_voided()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var older = document.Latest();
        document.Approved(older.Id, Now);
        var newer = document.Regenerated(older.Id, Now);
        document.Finalized(newer.Id, "newer"u8.ToArray(), Now);
        document.Void(newer.Id, DocumentVoidReason.AdministrativeVoid, Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.Finalize(older.Id, "older"u8.ToArray(), Now);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        older.Status.ShouldBe(DocumentLifecycleStatus.Approved);
    }

    [Fact]
    public void A_finalized_document_is_voided_with_a_known_reason_and_keeps_its_artifact()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        var context = DocumentAuditTestData.CreateContext();
        var draft = document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, Now, context);
        document.Finalized(revision.Id, "artifact"u8.ToArray(), Now);

        // Act
        var unknownReason = document.Void(revision.Id, (DocumentVoidReason)99, Now, context);
        var unknownRevision = document.Void(Guid.CreateVersion7(), DocumentVoidReason.AdministrativeVoid, Now, context);
        var voided = document.Void(revision.Id, DocumentVoidReason.AdministrativeVoid, Now, context);

        // Assert
        draft.Status.ShouldBe(ResultStatus.Conflict);
        unknownReason.ShouldBe(DocumentErrors.VoidReasonInvalid());
        unknownRevision.ShouldBe(DocumentErrors.DocumentNotFound());
        voided.IsSuccess.ShouldBeTrue();
        (revision.Status, revision.VoidReason).ShouldBe((DocumentLifecycleStatus.Voided, nameof(DocumentVoidReason.AdministrativeVoid)));
        document.GetFacts(revision.Id).ShouldNotBeNull().CopyArtifactContent().HasValue.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void An_artifact_names_the_renderer_that_produced_it(string rendererVersion)
    {
        // Act
        Action create = () => _ = new RenderedDocumentArtifact("artifact"u8.ToArray(), rendererVersion);

        // Assert
        create.ShouldThrow<ArgumentException>();
    }
}
