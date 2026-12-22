using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Creates the partner briefing and tour presentation generation handlers over valid branding and a fresh idempotency store.</summary>
internal static class AudienceGenerationHandlers
{
    /// <summary>Creates the partner briefing handler over valid branding.</summary>
    public static GeneratePartnerBriefingCommandHandler PartnerBriefing(IDocumentSourceQuery sources, ITourStore tourStore, FakeDocumentStore store) =>
        new(sources, tourStore, store, ValidBranding(), TimeProvider.System, DocumentIdempotencyTestData.Create());

    /// <summary>Creates the tour presentation handler over the given branding, or valid branding when none is given.</summary>
    public static GenerateTourPresentationCommandHandler TourPresentation(IDocumentSourceQuery sources, FakeDocumentStore store, DocumentBrandingSource? branding = null) =>
        new(sources, store, branding ?? ValidBranding(), TimeProvider.System, DocumentIdempotencyTestData.Create());

    private static DocumentBrandingSource ValidBranding() => DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings());
}
