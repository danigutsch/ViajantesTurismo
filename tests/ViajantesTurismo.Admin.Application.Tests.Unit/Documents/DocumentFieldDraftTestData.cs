using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Creates approved contract drafts around one chosen field.</summary>
internal static class DocumentFieldDraftTestData
{
    /// <summary>Creates an approved draft whose only field carries the given value and privacy classification.</summary>
    public static DocumentDraft CreateApproved(DateTime now, string value, DocumentPrivacyClassification classification)
    {
        var document = DocumentDraftBuilder.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            "tour-service-contract",
            "1",
            "SOURCE-VERSION",
            [DocumentField.Create("traveler-note", "Traveler note", value, classification, false).Value],
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now).Value;
        document.BeginReview(now).IsSuccess.ShouldBeTrue();
        document.Approve(now).IsSuccess.ShouldBeTrue();
        return document;
    }
}
