using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Creates approved contract drafts around one chosen field.</summary>
internal static class DocumentFieldDraftTestData
{
    /// <summary>Creates a document whose approved revision has only one field with the given value and privacy classification.</summary>
    public static TravelDocument CreateApproved(DateTimeOffset now, string value, DocumentPrivacyClassification classification)
    {
        var field = new DocumentContentField("traveler-note", "Traveler note", value, classification, IsEditable: false);
        var document = TravelDocumentBuilder.Create(
            createdAt: now,
            draft: TravelDocumentBuilder.Draft(Guid.CreateVersion7(), content: TravelDocumentBuilder.Content([field])));
        return document.Approved(document.Latest().Id, now);
    }
}
