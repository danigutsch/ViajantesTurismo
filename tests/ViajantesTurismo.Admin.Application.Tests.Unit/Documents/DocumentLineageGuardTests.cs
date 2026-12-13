using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentLineageGuardTests
{
    private static readonly DateTime Now = new(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Create_requires_a_booking_for_a_booking_document()
    {
        // Arrange
        var content = DocumentLineageTestData.CreateContent();

        // Act
        var result = DocumentLineage.Create(
            Guid.CreateVersion7(),
            Guid.Empty,
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            content,
            Now,
            DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().ContainsKey("bookingId").ShouldBeTrue();
    }

    [Fact]
    public void Restore_needs_at_least_one_revision()
    {
        // Arrange
        DocumentDraft[] revisions = [];

        Action restore = () => DocumentLineage.Restore(revisions);

        // Act
        var failure = restore.ShouldThrow<ArgumentException>();

        // Assert
        failure.ParamName.ShouldBe("revisions");
    }

    [Fact]
    public void CreateRevision_without_an_audit_context_adds_no_revision()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var current = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var result = lineage.CreateRevision(current.Id, DocumentLineageTestData.CreateContent("2"), Now, null!);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentAuditErrors.AuditContextRequired().ErrorDetails);
        lineage.Revisions.ShouldHaveSingleItem();
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void CreateRevision_from_a_revision_of_another_lineage_is_not_found()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();

        // Act
        var result = lineage.CreateRevision(
            Guid.CreateVersion7(), DocumentLineageTestData.CreateContent("2"), Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        lineage.Revisions.ShouldHaveSingleItem();
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Finalize_without_an_audit_context_leaves_the_revision_unsealed()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        lineage.BeginReview(revision.Id, Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        lineage.Approve(revision.Id, Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();

        // Act
        var result = lineage.Finalize(revision.Id, "artifact"u8.ToArray(), Now, null!, TestRenderer.Version);

        // Assert
        result.ShouldBe(DocumentAuditErrors.AuditContextRequired());
        revision.Status.ShouldBe(DocumentStatus.Approved);
        revision.HasAvailableFinalizedArtifact.ShouldBeFalse();
    }

    [Fact]
    public void Finalize_of_a_revision_outside_the_lineage_is_not_found()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();

        // Act
        var result = lineage.Finalize(Guid.CreateVersion7(), "artifact"u8.ToArray(), Now, DocumentAuditTestData.CreateContext(), TestRenderer.Version);

        // Assert
        result.ShouldBe(DocumentErrors.DocumentNotFound());
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Finalize_of_an_unapproved_revision_is_rejected_without_history_or_events()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();
        var revision = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var result = lineage.Finalize(revision.Id, "artifact"u8.ToArray(), Now, DocumentAuditTestData.CreateContext(), TestRenderer.Version);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentStatus.DraftGenerated);
        revision.HasAvailableFinalizedArtifact.ShouldBeFalse();
        lineage.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void EnsureSourceIsCurrent_of_a_revision_outside_the_lineage_is_not_found()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();

        // Act
        var result = lineage.EnsureSourceIsCurrent(Guid.CreateVersion7(), "SOURCE-VERSION-1");

        // Assert
        result.ShouldBe(DocumentErrors.DocumentNotFound());
    }
}
