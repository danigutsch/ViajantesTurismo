using System.Text;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Drives a generated document through review, approval and finalization as one actor.</summary>
internal static class AudienceDocumentWorkflow
{
    /// <summary>Reviews, approves and finalizes the document, asserting each step, and returns the sealed HTML.</summary>
    public static async Task<string> ReviewApproveAndFinalize(
        FakeDocumentStore store,
        IDocumentSourceQuery sources,
        Guid documentId,
        DocumentAuditContext actor,
        CancellationToken ct)
    {
        var reader = new DocumentSourceVersionReader(sources);
        (await new BeginDocumentReviewCommandHandler(store, TimeProvider.System)
            .Handle(new BeginDocumentReviewCommand(documentId, actor), ct)).IsSuccess.ShouldBeTrue();
        (await new ApproveDocumentCommandHandler(store, TimeProvider.System, reader)
            .Handle(new ApproveDocumentCommand(documentId, actor), ct)).IsSuccess.ShouldBeTrue();
        (await new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, reader)
            .Handle(new FinalizeDocumentCommand(documentId, actor), ct)).IsSuccess.ShouldBeTrue();
        var artifact = await store.ReadFinalizedArtifactContent(documentId, ct);
        return Encoding.UTF8.GetString(artifact.ShouldNotBeNull().Span);
    }
}
