using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Protects how staff edit, approve and take back a travel document.</summary>
[TestFocus(TestFocus.CoreBehavior)]
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TravelDocumentReviewTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 24, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Editing_a_draft_puts_it_under_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();

        // Act
        var result = document.EditField(revision.Id, "greeting", "Welcome", Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Welcome");
        document.Lineage.PendingAuditEntries.Select(entry => entry.Operation)
            .ShouldBe([DocumentLifecycleOperation.BeginReview, DocumentLifecycleOperation.EditField]);
    }

    [Fact]
    public void Editing_an_approved_revision_needs_a_new_approval()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);

        // Act
        var edit = document.EditField(revision.Id, "greeting", "Welcome", Now, DocumentAuditTestData.CreateContext());
        var finalize = document.Finalize(revision.Id, "artifact"u8.ToArray(), Now);

        // Assert
        edit.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
        finalize.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public void Repeating_the_value_of_an_approved_revision_keeps_its_approval()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.EditField(revision.Id, "greeting", "Welcome", Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var result = document.EditField(revision.Id, "greeting", "Welcome", Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
    }

    [Fact]
    public void A_refused_edit_leaves_a_draft_out_of_review()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        var context = DocumentAuditTestData.CreateContext();
        var longest = new string('v', DocumentLimits.MaxStaffOverrideLength);

        // Act
        var unknownRevision = document.EditField(Guid.CreateVersion7(), "greeting", "Welcome", Now, context);
        var unknownField = document.EditField(revision.Id, "missing-field", "value", Now, context);
        var readOnlyField = document.EditField(revision.Id, "booking-reference", "changed", Now, context);
        var tooLong = document.EditField(revision.Id, "greeting", longest + "v", Now, context);
        var statusAfterRefusals = revision.Status;
        var accepted = document.EditField(revision.Id, "greeting", longest, Now, context);

        // Assert
        unknownRevision.ShouldBe(DocumentErrors.DocumentNotFound());
        unknownField.ShouldBe(DocumentErrors.FieldNotFound());
        readOnlyField.ShouldBe(DocumentErrors.FieldIsNotEditable("booking-reference"));
        tooLong.ShouldBe(DocumentErrors.ValueTooLong("value", DocumentLimits.MaxStaffOverrideLength));
        statusAfterRefusals.ShouldBe(DocumentLifecycleStatus.DraftGenerated);
        accepted.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void A_finalized_revision_cannot_be_edited()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Finalized(revision.Id, "artifact"u8.ToArray(), Now);

        // Act
        var result = document.EditField(revision.Id, "greeting", "Welcome", Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        revision.Content.FindField("greeting").ShouldNotBeNull().RenderedValue.ShouldBe("Dear customer");
    }

    [Fact]
    public void A_revision_is_approved_only_under_review_and_with_its_current_source_and_template()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var beforeReview = document.Approve(revision.Id, Now);
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var changedSource = document.Approve(revision.Id, revision.Origin with
        {
            SourceVersion = "CHANGED"
        }, Now, context);
        var changedTemplate = document.Approve(revision.Id, revision.Origin with
        {
            TemplateVersion = "2"
        }, Now, context);
        var unknownRevision = document.Approve(Guid.CreateVersion7(), revision.Origin, Now, context);
        var approved = document.Approve(revision.Id, Now);

        // Assert
        beforeReview.Status.ShouldBe(ResultStatus.Conflict);
        changedSource.Status.ShouldBe(ResultStatus.Conflict);
        changedTemplate.Status.ShouldBe(ResultStatus.Conflict);
        unknownRevision.ShouldBe(DocumentErrors.DocumentNotFound());
        approved.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
    }

    [Fact]
    public void Review_begins_for_a_new_draft_and_again_after_requested_changes_only()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();

        // Act
        var generated = TravelDocument.CanBeginReview(revision);
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        var inReview = TravelDocument.CanBeginReview(revision);
        document.RequestChanges(revision.Id, Now, DocumentAuditTestData.CreateContext()).IsSuccess.ShouldBeTrue();
        var changesRequested = TravelDocument.CanBeginReview(revision);
        document.Finalized(revision.Id, "artifact"u8.ToArray(), Now);
        var finalized = TravelDocument.CanBeginReview(revision);

        // Assert
        (generated, inReview, changesRequested, finalized).ShouldBe((true, false, true, false));
    }

    [Fact]
    public void Changes_are_requested_only_for_a_revision_under_review_or_approved()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        var context = DocumentAuditTestData.CreateContext();

        // Act
        var draft = document.RequestChanges(revision.Id, Now, context);
        var unknownRevision = document.RequestChanges(Guid.CreateVersion7(), Now, context);
        document.Approved(revision.Id, Now);
        var approved = document.RequestChanges(revision.Id, Now.AddMinutes(1), context);

        // Assert
        draft.Status.ShouldBe(ResultStatus.Conflict);
        unknownRevision.ShouldBe(DocumentErrors.DocumentNotFound());
        approved.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.ChangesRequested);
        revision.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Withdrawing_approval_of_an_approved_revision_requests_changes()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Approved(revision.Id, Now);

        // Act
        var result = document.WithdrawApproval(revision.Id, Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.ChangesRequested);
    }

    [Fact]
    public void Withdrawing_approval_of_a_finalized_revision_voids_it()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var revision = document.Latest();
        document.Finalized(revision.Id, "artifact"u8.ToArray(), Now);

        // Act
        var result = document.WithdrawApproval(revision.Id, Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.IsSuccess.ShouldBeTrue();
        revision.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        revision.VoidReason.ShouldBe(nameof(DocumentVoidReason.ApprovalWithdrawn));
    }

    [Fact]
    public void Withdrawing_approval_of_an_unknown_revision_returns_not_found()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();

        // Act
        var result = document.WithdrawApproval(Guid.CreateVersion7(), Now, DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
