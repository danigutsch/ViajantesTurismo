using SharedKernel.DocumentRendering;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Carries the branding captured for one document revision.</summary>
/// <param name="Snapshot">The branding appearance the document renders.</param>
/// <param name="SourceRevision">The Branding settings revision the snapshot was captured from.</param>
internal sealed record CapturedBranding(DocumentBrandingSnapshot Snapshot, long SourceRevision);
