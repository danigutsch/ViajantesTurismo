using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentAuditRecordTests
{
    [Fact]
    public void Create_records_only_operation_metadata_with_a_24_month_retention()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);
        var actorId = "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4";
        var documentId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditRecord.Create(
            actorId,
            documentId,
            bookingId,
            2,
            DocumentAuditOperation.Finalize,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualFinalize,
            "9a3ca841b4354928861c660a6e4e1b99",
            occurredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = result.Value;
        record.ActorId.ShouldBe(actorId);
        record.DocumentId.ShouldBe(documentId);
        record.BookingId.ShouldBe(bookingId);
        record.DocumentRevision.ShouldBe(2);
        record.Operation.ShouldBe(DocumentAuditOperation.Finalize);
        record.Outcome.ShouldBe(DocumentAuditOutcome.Succeeded);
        record.ReasonCode.ShouldBe(DocumentAuditReasonCode.ManualFinalize);
        record.CorrelationId.ShouldBe("9a3ca841b4354928861c660a6e4e1b99");
        record.OccurredAtUtc.ShouldBe(occurredAt);
        record.RetentionExpiresAt.ShouldBe(occurredAt.AddMonths(DocumentAuditLimits.RetentionMonths));
    }

    [Fact]
    public void Create_allows_a_missing_document_rejection_without_booking_or_revision_metadata()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);
        var actorId = "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4";

        // Act
        var result = DocumentAuditRecord.Create(
            actorId,
            null,
            null,
            null,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound,
            "9a3ca841b4354928861c660a6e4e1b99",
            occurredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var record = result.Value;
        record.DocumentId.ShouldBeNull();
        record.BookingId.ShouldBeNull();
        record.DocumentRevision.ShouldBeNull();
    }

    [Fact]
    public void Create_rejects_blank_actor_metadata()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            " ",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "9a3ca841b4354928861c660a6e4e1b99",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_blank_correlation_metadata()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            " ",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_a_non_UTC_timestamp()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Local);

        // Act
        var result = DocumentAuditRecord.Create(
            "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "9a3ca841b4354928861c660a6e4e1b99",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_rejects_empty_resource_identifiers(bool emptyDocumentId)
    {
        // Arrange
        var documentId = emptyDocumentId ? Guid.Empty : Guid.CreateVersion7();
        var bookingId = emptyDocumentId ? Guid.CreateVersion7() : Guid.Empty;

        // Act
        var result = DocumentAuditRecord.Create(
            "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
            documentId,
            bookingId,
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "9a3ca841b4354928861c660a6e4e1b99",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc));

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Create_rejects_non_positive_document_revisions(int revision)
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            "9c5ff2e6-8b35-4f78-9df3-ef15af8e92a4",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            revision,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "9a3ca841b4354928861c660a6e4e1b99",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_undefined_audit_classifications()
    {
        // Arrange
        var documentId = Guid.CreateVersion7();
        var bookingId = Guid.CreateVersion7();
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var invalidOperation = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            1,
            (DocumentAuditOperation)int.MaxValue,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "correlation",
            occurredAt);
        var invalidOutcome = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            1,
            DocumentAuditOperation.Read,
            (DocumentAuditOutcome)int.MaxValue,
            DocumentAuditReasonCode.None,
            "correlation",
            occurredAt);
        var invalidReason = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            (DocumentAuditReasonCode)int.MaxValue,
            "correlation",
            occurredAt);

        // Assert
        invalidOperation.IsFailure.ShouldBeTrue();
        invalidOutcome.IsFailure.ShouldBeTrue();
        invalidReason.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.StateConflict)]
    public void Create_rejects_contradictory_outcome_reason_pairs(
        DocumentAuditOperation operation,
        DocumentAuditOutcome outcome,
        DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var documentId = operation == DocumentAuditOperation.Generate ? null : (Guid?)Guid.CreateVersion7();
        Guid? bookingId = operation == DocumentAuditOperation.Generate ? Guid.CreateVersion7() : null;

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            null,
            operation,
            outcome,
            reasonCode,
            "correlation",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc));

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditReasonCode.None)]
    [InlineData(DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.RequestChanges, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.ManualOperation)]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.ManualFinalize)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.ManualRegeneration)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.ManualVoid)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges, DocumentAuditReasonCode.ManualAcknowledgement)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.None)]
    public void Create_accepts_supported_success_reason_codes(
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            operation,
            DocumentAuditOutcome.Succeeded,
            reasonCode,
            "correlation",
            occurredAt);

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.TourNotFound)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditReasonCode.BrandingUnavailable)]
    [InlineData(DocumentAuditOperation.Read, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.BeginReview, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.RequestChanges, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.RequestChanges, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.UpdateField, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.TourNotFound)]
    [InlineData(DocumentAuditOperation.Approve, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.TourNotFound)]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.BookingNotFound)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.TourNotFound)]
    [InlineData(DocumentAuditOperation.Regenerate, DocumentAuditReasonCode.BrandingUnavailable)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Void, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.AcknowledgeChanges, DocumentAuditReasonCode.StateConflict)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.DocumentNotFound)]
    [InlineData(DocumentAuditOperation.Download, DocumentAuditReasonCode.ArtifactUnavailable)]
    public void Create_accepts_supported_rejection_reason_codes(
        DocumentAuditOperation operation,
        DocumentAuditReasonCode reasonCode)
    {
        // Arrange
        var unresolved = reasonCode == DocumentAuditReasonCode.DocumentNotFound;
        var documentId = operation == DocumentAuditOperation.Generate || unresolved ? null : (Guid?)Guid.CreateVersion7();
        Guid? bookingId = operation == DocumentAuditOperation.Generate ? Guid.CreateVersion7() : null;

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            null,
            operation,
            DocumentAuditOutcome.Rejected,
            reasonCode,
            "correlation",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc));

        // Assert
        result.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Create_rejects_success_with_incomplete_resource_metadata(
        bool omitDocument,
        bool omitBooking,
        bool omitRevision)
    {
        // Arrange
        var documentId = omitDocument ? null : (Guid?)Guid.CreateVersion7();
        var bookingId = omitBooking ? null : (Guid?)Guid.CreateVersion7();
        int? revision = omitRevision ? null : 1;

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            documentId,
            bookingId,
            revision,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.None,
            "correlation",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc));

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_revision_without_complete_resource_identifiers()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            Guid.CreateVersion7(),
            null,
            1,
            DocumentAuditOperation.Read,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound,
            "correlation",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_rejection_without_a_requested_resource()
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var result = DocumentAuditRecord.Create(
            "actor",
            null,
            null,
            null,
            DocumentAuditOperation.Generate,
            DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.BookingNotFound,
            "correlation",
            occurredAt);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_accepts_a_succeeded_hold_place_with_hold_ID_and_basis_only()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement, holdId, "LegalClaim");

        // Assert
        result.IsSuccess.ShouldBeTrue();
        result.Value.HoldId.ShouldBe(holdId);
        result.Value.HoldBasis.ShouldBe("LegalClaim");
    }

    [Theory]
    [InlineData(null, "LegalClaim")]
    [InlineData("00000000-0000-0000-0000-000000000001", null)]
    [InlineData("00000000-0000-0000-0000-000000000001", "legal claim of Jane Doe")]
    [InlineData("00000000-0000-0000-0000-000000000001", "Jane.Doe@example.invalid")]
    public void Create_rejects_a_succeeded_hold_record_without_a_valid_hold_ID_and_basis(string? holdId, string? basis)
    {
        // Arrange
        Guid? id = holdId is null ? null : Guid.Parse(holdId);

        // Act
        var result = DocumentAuditTestData.CreateHoldRecord(DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualHoldPlacement, id, basis);

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_a_hold_record_with_a_booking_or_a_lifecycle_reason()
    {
        // Arrange
        var holdId = Guid.CreateVersion7();

        // Act
        var lifecycleReason = DocumentAuditTestData.CreateHoldRecord(DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualOperation, holdId, "LegalClaim");
        var withBooking = DocumentAuditRecord.Create(
            "actor-0001",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOperation.PlaceHold,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualHoldPlacement,
            "9a3ca841b4354928861c660a6e4e1b99",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc),
            holdId,
            "LegalClaim");

        // Assert
        lifecycleReason.IsFailure.ShouldBeTrue();
        withBooking.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void Create_rejects_hold_metadata_on_a_non_hold_operation()
    {
        // Arrange
        var result = DocumentAuditRecord.Create(
            "actor-0001",
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            1,
            DocumentAuditOperation.Finalize,
            DocumentAuditOutcome.Succeeded,
            DocumentAuditReasonCode.ManualFinalize,
            "9a3ca841b4354928861c660a6e4e1b99",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc),
            Guid.CreateVersion7(),
            "LegalClaim");

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.PlaceHold, DocumentAuditReasonCode.HoldNotFound)]
    [InlineData(DocumentAuditOperation.ReleaseHold, DocumentAuditReasonCode.ArtifactUnavailable)]
    public void Create_rejects_a_hold_rejection_with_an_unsupported_reason(DocumentAuditOperation operation, DocumentAuditReasonCode reasonCode)
    {
        // Act
        var result = DocumentAuditRecord.Create(
            "actor-0001",
            Guid.CreateVersion7(),
            null,
            null,
            operation,
            DocumentAuditOutcome.Rejected,
            reasonCode,
            "9a3ca841b4354928861c660a6e4e1b99",
            new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc));

        // Assert
        result.IsFailure.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Read)]
    [InlineData(DocumentAuditOperation.Approve)]
    [InlineData(DocumentAuditOperation.PlaceHold)]
    public void Create_requires_no_resource_IDs_on_a_not_found_rejection(DocumentAuditOperation operation)
    {
        // Arrange
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var withId = DocumentAuditRecord.Create(
            "actor", Guid.CreateVersion7(), null, null, operation, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound, "correlation", occurredAt);
        var withoutId = DocumentAuditRecord.Create(
            "actor", null, null, null, operation, DocumentAuditOutcome.Rejected,
            DocumentAuditReasonCode.DocumentNotFound, "correlation", occurredAt);

        // Assert
        withId.IsFailure.ShouldBeTrue();
        withoutId.IsSuccess.ShouldBeTrue();
    }

    [Theory]
    [InlineData(DocumentAuditOperation.Finalize, DocumentAuditOutcome.Succeeded, DocumentAuditReasonCode.ManualFinalize, true)]
    [InlineData(DocumentAuditOperation.Generate, DocumentAuditOutcome.Rejected, DocumentAuditReasonCode.TourNotFound, false)]
    public void An_audit_record_may_name_the_tour_of_a_tour_document_instead_of_a_booking(
        DocumentAuditOperation operation, DocumentAuditOutcome outcome, DocumentAuditReasonCode reason, bool namesDocument)
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var occurredAt = new DateTime(2026, 7, 16, 8, 30, 0, DateTimeKind.Utc);

        // Act
        var tourOnly = DocumentAuditRecord.Create(
            "actor", namesDocument ? Guid.CreateVersion7() : null, null, namesDocument ? 1 : null, operation, outcome, reason,
            "9a3ca841b4354928861c660a6e4e1b99", occurredAt, tourId: tourId);
        var both = DocumentAuditRecord.Create(
            "actor", namesDocument ? Guid.CreateVersion7() : null, Guid.CreateVersion7(), namesDocument ? 1 : null, operation, outcome,
            reason, "9a3ca841b4354928861c660a6e4e1b99", occurredAt, tourId: tourId);
        var neither = DocumentAuditRecord.Create(
            "actor", namesDocument ? Guid.CreateVersion7() : null, null, namesDocument ? 1 : null, operation, outcome, reason,
            "9a3ca841b4354928861c660a6e4e1b99", occurredAt);

        // Assert
        tourOnly.Value.TourId.ShouldBe(tourId);
        tourOnly.Value.BookingId.ShouldBeNull();
        both.IsFailure.ShouldBeTrue();
        neither.IsFailure.ShouldBeTrue();
    }
}
