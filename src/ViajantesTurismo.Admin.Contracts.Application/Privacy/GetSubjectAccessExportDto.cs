namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>The access export of a verified data-subject request: the records Admin holds about the subject.</summary>
public sealed record GetSubjectAccessExportDto
{
    /// <summary>Gets the case the export fulfils.</summary>
    public required Guid CaseId
    {
        get; init;
    }

    /// <summary>Gets the Admin customer that is the subject.</summary>
    public required Guid SubjectCustomerId
    {
        get; init;
    }

    /// <summary>Gets when the export was generated.</summary>
    public required DateTimeOffset GeneratedAt
    {
        get; init;
    }

    /// <summary>Gets the generated document revisions linked to the subject.</summary>
    public required IReadOnlyList<GetSubjectDocumentExportDto> Documents
    {
        get; init;
    }

    /// <inheritdoc />
    public override string ToString() => "GetSubjectAccessExportDto [redacted]";
}
