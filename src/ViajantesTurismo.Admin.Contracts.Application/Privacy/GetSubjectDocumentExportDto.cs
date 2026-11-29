namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Describes one generated document revision linked to the subject. It carries metadata only; the artifact stays behind its audited download.</summary>
public sealed record GetSubjectDocumentExportDto
{
    /// <summary>Gets the revision identifier.</summary>
    public required Guid DocumentId
    {
        get; init;
    }

    /// <summary>Gets the lineage identifier.</summary>
    public required Guid DocumentLineageId
    {
        get; init;
    }

    /// <summary>Gets the source booking.</summary>
    public required Guid BookingId
    {
        get; init;
    }

    /// <summary>Gets the document type.</summary>
    public required string Type
    {
        get; init;
    }

    /// <summary>Gets the revision status.</summary>
    public required string Status
    {
        get; init;
    }

    /// <summary>Gets the revision number.</summary>
    public required int Revision
    {
        get; init;
    }

    /// <summary>Gets when the revision was generated.</summary>
    public required DateTimeOffset CreatedAt
    {
        get; init;
    }

    /// <summary>Gets when the revision was finalized, if it was.</summary>
    public DateTimeOffset? FinalizedAt
    {
        get; init;
    }
}
