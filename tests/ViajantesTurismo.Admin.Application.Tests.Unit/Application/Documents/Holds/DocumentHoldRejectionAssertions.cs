using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents.Holds;

/// <summary>Named expectations about the rejection evidence a document hold command deferred.</summary>
internal static class DocumentHoldRejectionAssertions
{
    /// <summary>Asserts a document-not-found rejection that names neither the document nor its lineage.</summary>
    /// <param name="audit">The deferred rejection evidence.</param>
    /// <returns>The rejection, for the checks that differ.</returns>
    public static DocumentRejectionAudit ShouldRejectAnUnknownDocument(this DocumentRejectionAudit? audit)
    {
        var record = audit.ShouldNotBeNull();
        record.ReasonCode.ShouldBe(DocumentAuditReasonCode.DocumentNotFound);
        record.DocumentId.ShouldBeNull();
        record.DocumentLineageId.ShouldBeNull();
        return record;
    }
}
