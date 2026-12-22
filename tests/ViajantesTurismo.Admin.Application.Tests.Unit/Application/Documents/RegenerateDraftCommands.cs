using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Creates the regeneration commands that the regenerate handler tests send.</summary>
internal static class RegenerateDraftCommands
{
    /// <summary>Creates a command that regenerates the document to version 2 of the tour service contract, with a fresh audit context and idempotency key.</summary>
    public static RegenerateDocumentDraftCommand ToContractVersion2(Guid documentId) =>
        new(documentId, DocumentTemplates.TourServiceContractId, "2", DocumentAuditTestData.CreateContext(), DocumentIdempotencyTestData.NewKey());
}
