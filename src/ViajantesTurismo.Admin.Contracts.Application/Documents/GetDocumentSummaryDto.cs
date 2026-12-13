namespace ViajantesTurismo.Admin.Contracts.Application;

/// <summary>Identifies one generated document revision in a list, without its content.</summary>
public sealed record GetDocumentSummaryDto
{
    /// <summary>Gets the opaque document revision identifier.</summary>
    public required Guid Id
    {
        get; init;
    }

    /// <summary>Gets the kind of the document.</summary>
    public required DocumentTypeDto Type
    {
        get; init;
    }

    /// <summary>Gets the revision number within the document.</summary>
    public required int Revision
    {
        get; init;
    }

    /// <summary>Gets the current lifecycle status of the revision.</summary>
    public required DocumentStatusDto Status
    {
        get; init;
    }

    /// <summary>Gets when the revision was last changed.</summary>
    public required DateTime UpdatedAt
    {
        get; init;
    }
}
