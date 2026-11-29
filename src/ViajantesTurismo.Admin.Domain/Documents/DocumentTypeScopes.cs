namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>Decides which source record a document type belongs to.</summary>
public static class DocumentTypeScopes
{
    /// <summary>Gets whether documents of the type belong to a tour rather than to a booking.</summary>
    /// <param name="type">The document type.</param>
    /// <returns><see langword="true"/> for a tour document; <see langword="false"/> for a booking document.</returns>
    public static bool BelongsToTour(this DocumentType type) => type == DocumentType.TourPresentation;
}
