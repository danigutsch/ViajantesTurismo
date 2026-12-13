using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Shared inputs and lookups for partner and tour-presentation document tests.</summary>
internal static class AudienceDocumentTestData
{
    /// <summary>Creates a usable branding snapshot.</summary>
    public static DocumentBrandingSnapshotValues Branding() => DocumentBrandingSnapshotFactory.FromProjection(
        DocumentBrandingTestData.ProjectionMatching(DocumentDraftTestData.CreateBrandingSettings(), 1));

    /// <summary>Creates a fresh idempotency key.</summary>
    public static SharedKernel.Idempotency.IdempotencyKey Key() => SharedKernel.Idempotency.IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));

    /// <summary>Returns the value of the single field with the given identifier.</summary>
    public static string Value(DocumentDraftContent content, string fieldId) =>
        content.Fields.Single(field => field.FieldId == fieldId).Value;
}
