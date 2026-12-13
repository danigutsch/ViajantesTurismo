using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Shared inputs and lookups for partner and tour-presentation document tests.</summary>
internal static class AudienceDocumentTestData
{
    /// <summary>Creates a usable branding snapshot.</summary>
    public static CapturedBranding Branding() => DocumentBrandingSnapshotFactory.FromProjection(
        DocumentBrandingTestData.ProjectionMatching(DocumentBrandingTestData.CreateSettings(), 1));

    /// <summary>Creates a fresh idempotency key.</summary>
    public static SharedKernel.Idempotency.IdempotencyKey Key() => SharedKernel.Idempotency.IdempotencyKey.From(Guid.CreateVersion7().ToString("N"));

    /// <summary>Returns the value of the single field with the given identifier.</summary>
    public static string Value(TravelDocumentDraft draft, string fieldId) =>
        draft.Content.FindField(fieldId).ShouldNotBeNull().Value;
}
