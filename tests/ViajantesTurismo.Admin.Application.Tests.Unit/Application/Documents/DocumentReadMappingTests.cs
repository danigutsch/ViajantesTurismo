using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Mappings;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentReadMappingTests
{
    [Theory]
    [InlineData(DocumentStatus.DraftGenerated, DocumentStatusDto.DraftGenerated)]
    [InlineData(DocumentStatus.InReview, DocumentStatusDto.InReview)]
    [InlineData(DocumentStatus.ChangesRequested, DocumentStatusDto.ChangesRequested)]
    [InlineData(DocumentStatus.Approved, DocumentStatusDto.Approved)]
    [InlineData(DocumentStatus.Finalized, DocumentStatusDto.Finalized)]
    [InlineData(DocumentStatus.Superseded, DocumentStatusDto.Superseded)]
    [InlineData(DocumentStatus.Voided, DocumentStatusDto.Voided)]
    public void Every_document_status_maps_to_the_contract_status_of_the_same_name(DocumentStatus status, DocumentStatusDto expected)
    {
        // Arrange
        // Act
        var mapped = DocumentMapper.MapToDocumentStatusDto(status);

        // Assert
        mapped.ShouldBe(expected);
    }

    [Theory]
    [InlineData("SOURCE-VERSION", false)]
    [InlineData("NEWER-SOURCE-VERSION", true)]
    public void Document_read_warns_about_freshness_only_when_the_current_source_differs(string currentSourceVersion, bool stale)
    {
        // Arrange
        var now = new DateTime(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);
        var document = DocumentDraftTestData.Create(now);
        document.BeginReview(now).IsSuccess.ShouldBeTrue();

        // Act
        var dto = DocumentMapper.MapToGetDocumentDto(document, Option.Some(currentSourceVersion));

        // Assert
        dto.Id.ShouldBe(document.Id);
        dto.Status.ShouldBe(DocumentStatusDto.InReview);
        dto.SourceVersion.ShouldBe("SOURCE-VERSION");
        dto.ReviewFreshnessWarnings.HasFlag(DocumentReviewFreshnessWarningsDto.SourceChanged).ShouldBe(stale);
        dto.ReviewFreshnessWarnings.HasFlag(DocumentReviewFreshnessWarningsDto.SourceUnavailable).ShouldBeFalse();
    }

    [Fact]
    public void Hold_read_without_a_pending_release_reports_an_overdue_hold_as_still_restraining()
    {
        // Arrange
        var harness = DocumentHoldHarness.Create();
        var hold = DocumentHoldReadTestData.AddHold(harness, harness.LineageId, harness.Now.AddDays(-1));

        // Act
        var dto = DocumentHoldMapper.MapToGetDocumentHoldDto(hold, harness.Now);

        // Assert
        dto.Id.ShouldBe(hold.Id);
        dto.Basis.ShouldBe(hold.Basis.ToString());
        dto.ReviewDueAt.ShouldBe(harness.Now.AddDays(-1));
        dto.IsRestraining.ShouldBeTrue();
    }
}
