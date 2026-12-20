using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Mappings;

public sealed class DocumentMapperTests
{
    [Fact]
    public void A_document_projection_lists_its_fields_in_sort_order()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero));
        var revision = document.Latest();

        // Act
        var dto = DocumentMapper.MapToGetDocumentDto(document, revision, default);

        // Assert
        dto.Id.ShouldBe(revision.Id);
        dto.BookingId.ShouldBe(document.BookingId);
        dto.Fields.Select(field => field.FieldId).ShouldBe(["booking-reference", "greeting"]);
    }

    [Fact]
    public void A_document_projection_reports_whether_manual_review_is_required()
    {
        // Arrange
        var now = new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero);
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var initial = document.Latest();
        var replacement = document.Regenerated(initial.Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2"));

        // Act
        var initialDto = DocumentMapper.MapToGetDocumentDto(document, initial, default);
        var replacementDto = DocumentMapper.MapToGetDocumentDto(document, replacement, default);

        // Assert
        initialDto.RequiresManualReview.ShouldBeFalse();
        replacementDto.RequiresManualReview.ShouldBeTrue();
    }

    [Theory]
    [InlineData("1", "SOURCE-VERSION", DocumentManualReviewReasonsDto.None)]
    [InlineData("1", "SOURCE-VERSION-NEW", DocumentManualReviewReasonsDto.SourceChanged)]
    [InlineData("2", "SOURCE-VERSION", DocumentManualReviewReasonsDto.TemplateChanged)]
    [InlineData("2", "SOURCE-VERSION-NEW", DocumentManualReviewReasonsDto.SourceChanged | DocumentManualReviewReasonsDto.TemplateChanged)]
    public void A_document_projection_reports_the_manual_review_reasons(
        string templateVersion,
        string sourceVersion,
        DocumentManualReviewReasonsDto expected)
    {
        // Arrange
        var now = new DateTimeOffset(2026, 1, 5, 10, 0, 0, TimeSpan.Zero);
        var document = TravelDocumentBuilder.Create(createdAt: now);
        var replacement = document.Regenerated(
            document.Latest().Id, now, TravelDocumentBuilder.Draft(document.Lineage.SourceId, templateVersion, sourceVersion));

        // Act
        var dto = DocumentMapper.MapToGetDocumentDto(document, replacement, default);

        // Assert
        dto.ManualReviewReasons.ShouldBe(expected);
    }

    [Fact]
    public void An_undefined_manual_review_reason_is_rejected_with_its_value()
    {
        // Arrange
        Func<object?> map = () => DocumentMapper.MapToDocumentManualReviewReasonsDto((DocumentManualReviewReasons)64);

        // Act
        var exception = map.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe("reasons");
        exception.Message.ShouldStartWith("Invalid document manual review reasons value.", StringComparison.Ordinal);
    }

    [Fact]
    public void A_document_projection_rejects_a_missing_document()
    {
        // Arrange
        Func<object?> map = () => DocumentMapper.MapToGetDocumentDto(null!, TravelDocumentBuilder.Create().Latest(), default);

        // Act
        var exception = map.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("document");
    }

    [Fact]
    public void A_document_projection_rejects_a_revision_of_another_document()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create();
        var foreignRevision = TravelDocumentBuilder.Create().Latest();
        Func<object?> map = () => DocumentMapper.MapToGetDocumentDto(document, foreignRevision, default);

        // Act
        var exception = map.ShouldThrow<ArgumentException>();

        // Assert
        exception.ParamName.ShouldBe("revision");
        exception.Message.ShouldStartWith("The revision belongs to another document.", StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DocumentType.BookingConfirmationContract, DocumentTypeDto.BookingConfirmationContract)]
    [InlineData(DocumentType.PaymentInstructions, DocumentTypeDto.PaymentInstructions)]
    [InlineData(DocumentType.PartnerBriefing, DocumentTypeDto.PartnerBriefing)]
    [InlineData(DocumentType.TourPresentation, DocumentTypeDto.TourPresentation)]
    public void Each_document_type_maps_to_its_public_counterpart(DocumentType type, DocumentTypeDto expected)
    {
        // Act
        var mapped = DocumentMapper.MapToDocumentTypeDto(type);

        // Assert
        mapped.ShouldBe(expected);
    }

    [Fact]
    public void An_undefined_document_type_is_rejected_with_its_value()
    {
        // Arrange
        Func<object?> map = () => DocumentMapper.MapToDocumentTypeDto((DocumentType)999);

        // Act
        var exception = map.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe("type");
        exception.Message.ShouldStartWith("Invalid document type value.", StringComparison.Ordinal);
    }

    [Fact]
    public void An_undefined_document_status_is_rejected_with_its_value()
    {
        // Arrange
        Func<object?> map = () => DocumentMapper.MapToDocumentStatusDto((DocumentLifecycleStatus)999);

        // Act
        var exception = map.ShouldThrow<ArgumentOutOfRangeException>();

        // Assert
        exception.ParamName.ShouldBe("status");
        exception.Message.ShouldStartWith("Invalid document status value.", StringComparison.Ordinal);
    }
}
