namespace ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Tours;

/// <summary>Materializes one stored Gallery operations audit row exactly as PostgreSQL holds it.</summary>
internal sealed class GalleryAccessAuditRow
{
    /// <summary>Gets the stored access name.</summary>
    public string Access { get; init; } = string.Empty;

    /// <summary>Gets the stored actor subject.</summary>
    public string ActorId { get; init; } = string.Empty;

    /// <summary>Gets the stored Catalog tour, when the read named one.</summary>
    public Guid? CatalogTourId
    {
        get; init;
    }

    /// <summary>Gets the stored placement sequence, when the read named one.</summary>
    public long? Sequence
    {
        get; init;
    }

    /// <summary>Gets the stored workflow or original wake identifier, when the read named one.</summary>
    public Guid? WorkflowCorrelationId
    {
        get; init;
    }

    /// <summary>Gets whether the read found retained metadata.</summary>
    public bool Found
    {
        get; init;
    }
}
