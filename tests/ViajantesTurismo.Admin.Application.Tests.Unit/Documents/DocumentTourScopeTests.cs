using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Covers documents that belong to a tour rather than a booking, such as tour presentations.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentTourScopeTests
{
    [Fact]
    public void A_tour_presentation_lineage_belongs_to_its_tour_and_names_no_booking()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();

        // Act
        var result = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            tourId,
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());

        // Assert
        var lineage = result.Value;
        lineage.TourId.ShouldBe(tourId);
        lineage.BookingId.ShouldBeNull();
        var revision = lineage.Revisions.ShouldHaveSingleItem();
        revision.TourId.ShouldBe(tourId);
        revision.BookingId.ShouldBeNull();
        var audit = lineage.GetDomainEvents().ShouldHaveSingleItem().ShouldBeOfType<DocumentLifecycleAuditDomainEvent>();
        audit.TourId.ShouldBe(tourId);
        audit.BookingId.ShouldBeNull();
    }

    [Theory]
    [InlineData(DocumentType.BookingConfirmationContract)]
    [InlineData(DocumentType.PartnerBriefing)]
    [InlineData(DocumentType.PaymentInstructions)]
    public void A_booking_document_type_cannot_belong_to_a_tour(DocumentType type)
    {
        // Act
        var result = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            type,
            DocumentAudience.Customer,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_tour_document_type_cannot_belong_to_a_booking()
    {
        // Act
        var result = DocumentLineage.Create(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_tour_lineage_requires_a_lineage_identifier()
    {
        // Act
        var result = DocumentLineage.CreateForTour(
            Guid.Empty,
            Guid.CreateVersion7(),
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_tour_lineage_requires_a_tour_identifier()
    {
        // Act
        var result = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            Guid.Empty,
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            DocumentAuditTestData.CreateContext());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_replacement_revision_keeps_the_tour_scope()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var now = new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);
        var lineage = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            tourId, DocumentType.TourPresentation, DocumentAudience.Prospect, DocumentLineageTestData.CreateTourContent(), now,
            DocumentAuditTestData.CreateContext()).Value;

        // Act
        var replacement = lineage.CreateRevision(lineage.Revisions[0].Id, DocumentLineageTestData.CreateTourContent(sourceVersion: "NEW"), now,
            DocumentAuditTestData.CreateContext());

        // Assert
        replacement.Value.TourId.ShouldBe(tourId);
        replacement.Value.BookingId.ShouldBeNull();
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

    [Fact]
    public void A_tour_lineage_requires_an_audit_context()
    {
        // Act
        var result = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DocumentType.TourPresentation,
            DocumentAudience.Prospect,
            DocumentLineageTestData.CreateTourContent(),
            new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc),
            null!);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_template_check_for_an_unknown_revision_reports_the_document_as_not_found()
    {
        // Arrange
        var lineage = DocumentLineageTestData.Create();

        // Act
        var result = lineage.EnsureTemplateIsCurrent(Guid.CreateVersion7(), DocumentTemplates.Registry);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
    }
}
