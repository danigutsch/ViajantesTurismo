using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentManualReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void An_initial_revision_does_not_require_manual_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);

        // Act
        var revision = document.Revisions.ShouldHaveSingleItem();

        // Assert
        revision.RequiresManualReview.ShouldBeFalse();
        revision.ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.None);
    }

    [Fact]
    public void A_regenerated_revision_with_unchanged_versions_does_not_require_manual_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var previous = document.Lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var result = document.Regenerate(
            previous.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId), Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.GetFacts(result.Value.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        document.GetFacts(result.Value.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.None);
    }

    [Theory]
    [InlineData("1", "SOURCE-VERSION-NEW", DocumentManualReviewReasons.SourceChanged)]
    [InlineData("2", "SOURCE-VERSION", DocumentManualReviewReasons.TemplateChanged)]
    [InlineData("2", "SOURCE-VERSION-NEW", DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged)]
    public void A_regenerated_revision_requires_manual_review_when_source_or_template_changed(
        string templateVersion,
        string sourceVersion,
        DocumentManualReviewReasons expected)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var previous = document.Lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var result = document.Regenerate(
            previous.Id,
            TravelDocumentBuilder.Draft(document.Lineage.SourceId, templateVersion, sourceVersion),
            Now,
            DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.GetFacts(result.Value.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        document.GetFacts(result.Value.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(expected);
    }

    [Fact]
    public void An_unacknowledged_review_requirement_carries_over_to_the_next_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        var second = document.Regenerate(
            first.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "1", "SOURCE-VERSION-NEW"), Now, context).Value;

        // Act
        var third = document.Regenerate(
            second.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "1", "SOURCE-VERSION-NEW"), Now, context).Value;

        // Assert
        document.GetFacts(third.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        document.GetFacts(third.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.SourceChanged);
    }

    [Fact]
    public void An_acknowledged_review_requirement_does_not_carry_over_to_an_unchanged_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        var second = document.Regenerate(
            first.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "1", "SOURCE-VERSION-NEW"), Now, context).Value;
        document.BeginReview(second.Id, Now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(second.Id, context).IsSuccess.ShouldBeTrue();

        // Act
        var third = document.Regenerate(
            second.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "1", "SOURCE-VERSION-NEW"), Now, context).Value;

        // Assert
        document.GetFacts(third.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
    }

    [Fact]
    public void Approve_is_blocked_with_a_conflict_until_the_changes_are_acknowledged()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Regenerate(
            document.Lineage.Revisions.ShouldHaveSingleItem().Id,
            TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2", "source-version-2"),
            Now,
            context).Value;
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();

        // Act
        var result = document.Approve(revision.Id, Now);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.ManualReviewRequired().ErrorDetails.ShouldNotBeNull().Detail);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        document.Lineage.PendingAuditEntries.ShouldBeEmpty();
    }

    [Fact]
    public void Approve_succeeds_after_the_changes_are_acknowledged_and_records_the_acknowledgement()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Regenerate(
            document.Lineage.Revisions.ShouldHaveSingleItem().Id,
            TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2", "source-version-2"),
            Now,
            context).Value;
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();

        // Act
        var acknowledge = document.AcknowledgeChanges(revision.Id, context);
        var approve = document.Approve(revision.Id, Now.AddMinutes(2));

        // Assert
        acknowledge.IsSuccess.ShouldBeTrue();
        approve.IsSuccess.ShouldBeTrue();
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        document.GetFacts(revision.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(
            DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        var acknowledged = document.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<DocumentChangesAcknowledgedDomainEvent>();
        acknowledged.ShouldBe(new DocumentChangesAcknowledgedDomainEvent(
            context.ActorId, context.CorrelationId, revision.Id, document.BookingId, document.TourId, revision.Number));
        document.Lineage.PendingAuditEntries.ShouldHaveSingleItem().Operation.ShouldBe(DocumentLifecycleOperation.Approve);
    }

    [Fact]
    public void AcknowledgeChanges_requires_the_revision_to_be_under_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Regenerate(
            document.Lineage.Revisions.ShouldHaveSingleItem().Id,
            TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2"),
            Now,
            context).Value;
        document.Lineage.ClearPendingAuditEntries();

        // Act
        var result = document.AcknowledgeChanges(revision.Id, context);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        document.Lineage.PendingAuditEntries.ShouldBeEmpty();
    }

    [Fact]
    public void AcknowledgeChanges_conflicts_when_no_manual_review_is_pending()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        document.Lineage.ClearPendingAuditEntries();

        // Act
        var result = document.AcknowledgeChanges(revision.Id, context);

        // Assert
        result.IsFailure.ShouldBeTrue();
        result.Status.ShouldBe(ResultStatus.Conflict);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe(DocumentErrors.NoManualReviewPending().ErrorDetails.ShouldNotBeNull().Detail);
        document.Lineage.PendingAuditEntries.ShouldBeEmpty();
    }

    [Fact]
    public void AcknowledgeChanges_reports_a_missing_revision()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var missing = document.AcknowledgeChanges(Guid.CreateVersion7(), context);

        // Assert
        missing.Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public void A_revision_with_requested_changes_keeps_an_acknowledged_review_acknowledged()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Regenerate(
            document.Lineage.Revisions.ShouldHaveSingleItem().Id,
            TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2"),
            Now,
            context).Value;
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        document.AcknowledgeChanges(revision.Id, context).IsSuccess.ShouldBeTrue();
        document.RequestChanges(revision.Id, Now, context).IsSuccess.ShouldBeTrue();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var approve = document.Approve(revision.Id, Now);

        // Assert
        approve.IsSuccess.ShouldBeTrue();
    }
}
