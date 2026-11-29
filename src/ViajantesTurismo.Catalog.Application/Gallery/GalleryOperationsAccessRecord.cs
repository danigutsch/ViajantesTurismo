namespace ViajantesTurismo.Catalog.Application.Gallery;

/// <summary>Describes one audited Gallery operations read without payloads, errors or personal data.</summary>
/// <param name="Access">The audited read.</param>
/// <param name="ActorId">The authenticated operator subject.</param>
/// <param name="CatalogTourId">The Catalog tour, when the read named one.</param>
/// <param name="Sequence">The placement sequence, when the read named one.</param>
/// <param name="WorkflowCorrelationId">The workflow or original wake identifier, when the read named one.</param>
/// <param name="Found">Whether the read returned retained metadata.</param>
public sealed record GalleryOperationsAccessRecord(
    GalleryOperationsAccess Access,
    string ActorId,
    Guid? CatalogTourId,
    long? Sequence,
    Guid? WorkflowCorrelationId,
    bool Found);
