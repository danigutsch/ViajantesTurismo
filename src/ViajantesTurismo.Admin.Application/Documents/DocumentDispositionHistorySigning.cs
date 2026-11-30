using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Holds the signing keys the deployment configured for disposition history exports, or none. Without a key the export and
/// the replay refuse; there is no unsigned mode.
/// </summary>
/// <param name="keyRing">The configured keys, or null when the deployment configured none.</param>
public sealed class DocumentDispositionHistorySigning(DocumentDispositionHistoryKeyRing? keyRing)
{
    /// <summary>Gets the configured keys, or null when the deployment configured none.</summary>
    public DocumentDispositionHistoryKeyRing? KeyRing { get; } = keyRing;
}
