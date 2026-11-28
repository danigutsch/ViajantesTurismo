using ViajantesTurismo.Catalog.Application.Gallery;

namespace ViajantesTurismo.Catalog.Infrastructure.Tours;

/// <summary>Stores one audited Gallery operations read.</summary>
internal sealed class GalleryOperationsAccessAuditEntity
{
    /// <summary>The PostgreSQL schema for Catalog operations audits.</summary>
    internal const string Schema = "operations";

    /// <summary>The table for Gallery operations reads.</summary>
    internal const string TableName = "gallery_access_audit";

    /// <summary>The maximum stored length of an actor subject.</summary>
    internal const int MaxActorIdLength = 128;

    /// <summary>Gets the time-ordered audit identifier.</summary>
    public Guid Id
    {
        get; init;
    }

    /// <summary>Gets the audited read.</summary>
    public GalleryOperationsAccess Access
    {
        get; init;
    }

    /// <summary>Gets the authenticated operator subject.</summary>
    public string ActorId { get; init; } = string.Empty;

    /// <summary>Gets the Catalog tour named by the read.</summary>
    public Guid? CatalogTourId
    {
        get; init;
    }

    /// <summary>Gets the placement sequence named by the read.</summary>
    public long? Sequence
    {
        get; init;
    }

    /// <summary>Gets the workflow or original wake identifier named by the read.</summary>
    public Guid? WorkflowCorrelationId
    {
        get; init;
    }

    /// <summary>Gets whether the read returned retained metadata.</summary>
    public bool Found
    {
        get; init;
    }

    /// <summary>Gets when the read occurred.</summary>
    public DateTimeOffset OccurredAtUtc
    {
        get; init;
    }
}
