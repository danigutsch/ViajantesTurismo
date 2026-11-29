namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Contains a finalized document artifact for a mediated delivery boundary.</summary>
/// <param name="DocumentId">The finalized document revision.</param>
/// <param name="BookingId">The source booking, or <see langword="null"/> for a tour document.</param>
/// <param name="Revision">The revision number.</param>
/// <param name="Content">The sealed artifact bytes.</param>
/// <param name="FileName">The opaque artifact file name.</param>
public sealed record FinalizedDocumentArtifact(
    Guid DocumentId,
    Guid? BookingId,
    int Revision,
    ReadOnlyMemory<byte> Content,
    string FileName)
{
    /// <summary>Gets the source tour of a tour document, or <see langword="null"/> for a booking document.</summary>
    public Guid? TourId
    {
        get; init;
    }
}
