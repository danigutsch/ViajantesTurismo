using System.Text;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Drives a generated document through review, approval and finalization as one actor.</summary>
internal static class AudienceDocumentWorkflow
{
    /// <summary>
    /// Reviews, approves and finalizes the document, stopping at the first refused step, and returns what each step
    /// answered. It checks nothing: the test calls <see cref="AudienceDocumentWorkflowOutcome.ShouldHaveFinalized" />.
    /// </summary>
    public static async Task<AudienceDocumentWorkflowOutcome> ReviewApproveAndFinalize(
        FakeDocumentStore store,
        IDocumentSourceQuery sources,
        Guid documentId,
        DocumentAuditContext actor,
        CancellationToken ct)
    {
        var reader = new DocumentSourceVersionReader(sources);
        var reviewed = await new BeginDocumentReviewCommandHandler(store, TimeProvider.System)
            .Handle(new BeginDocumentReviewCommand(documentId, actor), ct);
        if (reviewed.IsFailure)
        {
            return new AudienceDocumentWorkflowOutcome(reviewed, null, null, null);
        }

        var approved = await new ApproveDocumentCommandHandler(store, TimeProvider.System, reader)
            .Handle(new ApproveDocumentCommand(documentId, actor), ct);
        if (approved.IsFailure)
        {
            return new AudienceDocumentWorkflowOutcome(reviewed, approved, null, null);
        }

        var finalized = await new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, reader)
            .Handle(new FinalizeDocumentCommand(documentId, actor), ct);
        if (finalized.IsFailure)
        {
            return new AudienceDocumentWorkflowOutcome(reviewed, approved, finalized, null);
        }

        var artifact = await store.ReadFinalizedArtifactContent(documentId, ct);
        return new AudienceDocumentWorkflowOutcome(
            reviewed, approved, finalized, artifact is null ? null : Encoding.UTF8.GetString(artifact.Value.Span));
    }
}
