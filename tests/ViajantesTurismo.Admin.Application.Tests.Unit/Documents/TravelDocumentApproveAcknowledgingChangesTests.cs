using SharedKernel.DocumentWorkflow;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Approving while acknowledging changes is one decision: it acknowledges only when the approval itself succeeds.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentApproveAcknowledgingChangesTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Approving_a_regenerated_revision_acknowledges_the_changes_and_approves_in_one_step()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = RegeneratedRevisionTestData.WithChanges(document, context, Now);
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.ApproveAcknowledgingChanges(revision.Id, revision.Origin, Now.AddMinutes(2), context);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        document.GetDomainEvents().ShouldHaveSingleItem().ShouldBe(new DocumentChangesAcknowledgedDomainEvent(
            context.ActorId, context.CorrelationId, revision.Id, document.BookingId, document.TourId, revision.Number));
    }

    [Fact]
    public void A_revision_without_pending_changes_is_approved_without_an_acknowledgement()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var revision = document.Lineage.Revisions.ShouldHaveSingleItem();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.ApproveAcknowledgingChanges(revision.Id, revision.Origin, Now.AddMinutes(2), DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        document.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_refused_approval_leaves_the_changes_unacknowledged_and_raises_no_event()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = RegeneratedRevisionTestData.WithChanges(document, context, Now);
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var movedOn = new DocumentOrigin(revision.Origin.SourceId, "source-version-3", revision.Origin.TemplateId, revision.Origin.TemplateVersion);

        // Act
        var result = document.ApproveAcknowledgingChanges(revision.Id, movedOn, Now.AddMinutes(2), context);

        // Assert
        result.IsFailure.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        document.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_revision_that_is_not_under_review_is_not_acknowledged_by_an_approval()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = RegeneratedRevisionTestData.WithChanges(document, context, Now);

        // Act
        var result = document.ApproveAcknowledgingChanges(revision.Id, revision.Origin, Now.AddMinutes(2), context);

        // Assert
        result.IsFailure.ShouldBeTrue();
        document.GetFacts(revision.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeTrue();
        document.GetDomainEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Changes_carried_over_two_regenerations_are_acknowledged_by_one_approval()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var first = RegeneratedRevisionTestData.WithChanges(document, context, Now);
        var second = document.Regenerate(first.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "1", "SOURCE-VERSION-NEW"), Now, context).Value;
        document.BeginReview(second.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.ApproveAcknowledgingChanges(second.Id, second.Origin, Now.AddMinutes(2), context);

        // Assert
        document.GetFacts(second.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.SourceChanged | DocumentManualReviewReasons.TemplateChanged);
        result.IsSuccess.ShouldBeTrue();
        document.GetFacts(second.Id).ShouldNotBeNull().RequiresManualReview.ShouldBeFalse();
        document.GetDomainEvents().ShouldHaveSingleItem();
    }

    [Theory]
    [InlineData("1", "SOURCE-VERSION-NEW", DocumentManualReviewReasons.SourceChanged)]
    [InlineData("2", "SOURCE-VERSION", DocumentManualReviewReasons.TemplateChanged)]
    public void A_source_or_a_template_change_alone_is_acknowledged_by_the_approval(string templateVersion, string sourceVersion, DocumentManualReviewReasons reason)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var context = DocumentAuditTestData.CreateContext();
        var revision = document.Regenerate(
            document.Lineage.Revisions.ShouldHaveSingleItem().Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, templateVersion, sourceVersion), Now, context).Value;
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.ApproveAcknowledgingChanges(revision.Id, revision.Origin, Now.AddMinutes(2), context);

        // Assert
        document.GetFacts(revision.Id).ShouldNotBeNull().ManualReviewReasons.ShouldBe(reason);
        result.IsSuccess.ShouldBeTrue();
        document.GetDomainEvents().ShouldHaveSingleItem();
    }
}
