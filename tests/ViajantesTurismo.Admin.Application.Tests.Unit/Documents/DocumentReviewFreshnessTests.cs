using ViajantesTurismo.Admin.Testing.Builders;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

public sealed class DocumentReviewFreshnessTests
{
    private static readonly DateTimeOffset Now = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("1", "SOURCE-VERSION", DocumentReviewFreshnessWarnings.None)]
    [InlineData("1", "CHANGED-SOURCE", DocumentReviewFreshnessWarnings.SourceChanged)]
    [InlineData("2", "SOURCE-VERSION", DocumentReviewFreshnessWarnings.TemplateChanged)]
    [InlineData("1", null, DocumentReviewFreshnessWarnings.SourceUnavailable)]
    [InlineData("2", null, DocumentReviewFreshnessWarnings.SourceUnavailable | DocumentReviewFreshnessWarnings.TemplateChanged)]
    public void A_reviewing_contract_reports_current_freshness_without_changing_its_status(
        string templateVersion,
        string? sourceVersion,
        DocumentReviewFreshnessWarnings expected)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now, templateVersion: templateVersion);
        var revision = document.Latest();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var warnings = document.AssessReviewFreshness(revision.Id, Option.FromNullable(sourceVersion));

        // Assert
        document.CanAssessReviewFreshness(revision.Id).ShouldBeTrue();
        warnings.ShouldBe(expected);
        revision.Status.ShouldBe(DocumentLifecycleStatus.InReview);
    }

    [Fact]
    public void An_approved_contract_still_reports_staleness_before_finalization()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now);
        var revision = document.Latest();
        document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        document.Approve(revision.Id, Now).IsSuccess.ShouldBeTrue();

        // Act
        var warnings = document.AssessReviewFreshness(revision.Id, Option.Some("CHANGED-SOURCE"));

        // Assert
        document.CanAssessReviewFreshness(revision.Id).ShouldBeTrue();
        warnings.ShouldBe(DocumentReviewFreshnessWarnings.SourceChanged);
        revision.Status.ShouldBe(DocumentLifecycleStatus.Approved);
    }

    [Theory]
    [InlineData(DocumentType.BookingConfirmationContract, false)]
    [InlineData(DocumentType.PaymentInstructions, true)]
    public void Review_freshness_is_assessed_only_for_contracts_awaiting_a_decision(
        DocumentType type,
        bool beginReview)
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: Now, type: type);
        var revision = document.Latest();
        if (beginReview)
        {
            document.BeginReview(revision.Id, Now).IsSuccess.ShouldBeTrue();
        }

        // Act
        var warnings = document.AssessReviewFreshness(revision.Id, Option.None<string>());

        // Assert
        document.CanAssessReviewFreshness(revision.Id).ShouldBeFalse();
        warnings.ShouldBe(DocumentReviewFreshnessWarnings.None);
    }
}
