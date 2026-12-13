using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentDraftGuardTests
{
    private static readonly DateTime Now = new(2026, 7, 20, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Draft_that_was_not_approved_cannot_be_sealed(bool inReview)
    {
        // Arrange
        var draft = DocumentDraftTestData.Create(Now);
        if (inReview)
        {
            draft.BeginReview(Now).IsSuccess.ShouldBeTrue();
        }

        var statusBefore = draft.Status;

        // Act
        var result = draft.Finalize("artifact"u8.ToArray(), Now, TestRenderer.Version);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        draft.Status.ShouldBe(statusBefore);
        draft.FinalizedAt.ShouldBeNull();
        draft.HasAvailableFinalizedArtifact.ShouldBeFalse();
        draft.HasSealedContent(new string('0', 64)).ShouldBeFalse();
    }

    [Fact]
    public void Tour_document_needs_a_real_tour()
    {
        // Arrange
        var content = DocumentLineageTestData.CreateTourContent();

        // Act
        var result = DocumentDraft.CreateForLineage(
            Guid.CreateVersion7(), null, Guid.Empty, DocumentType.TourPresentation, DocumentAudience.Customer, content, Now);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentErrors.InvalidValue("tourId").ErrorDetails);
    }

    [Fact]
    public void Document_cannot_belong_to_both_a_booking_and_a_tour()
    {
        // Arrange
        var content = DocumentLineageTestData.CreateContent();

        // Act
        var result = DocumentDraft.CreateForLineage(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            content,
            Now);

        // Assert
        result.ErrorDetails.ShouldBe(DocumentErrors.InvalidValue("tourId").ErrorDetails);
    }
}
