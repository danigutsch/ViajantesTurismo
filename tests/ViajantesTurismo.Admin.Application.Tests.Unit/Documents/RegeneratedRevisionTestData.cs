using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds regenerated revisions that carry changes awaiting acknowledgement.</summary>
internal static class RegeneratedRevisionTestData
{
    /// <summary>Regenerates the only revision of the document with a changed source and template.</summary>
    public static DocumentRevision WithChanges(TravelDocument document, DocumentAuditContext context, DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var replaced = document.Lineage.Revisions.Single();
        return document.Regenerate(replaced.Id, TravelDocumentBuilder.Draft(document.Lineage.SourceId, "2", "source-version-2"),
            createdAt, context).Value;
    }
}
