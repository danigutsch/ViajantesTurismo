using SharedKernel.DocumentWorkflow;

namespace ViajantesTurismo.AppHost.Tests.Admin.Infrastructure.Documents;

/// <summary>Assertions on a stored document revision compared with the same revision in another database.</summary>
internal static class DocumentRevisionShouldExtensions
{
    /// <summary>Asserts that the revision carries the void reason, update time, finalization time and artifact of the source revision.</summary>
    public static void ShouldBeVoidedAsRecordedBy(this DocumentRevision restored, DocumentRevision source)
    {
        (restored.VoidReason, restored.UpdatedAt, restored.FinalizedAt, restored.Artifact)
            .ShouldBe((source.VoidReason, source.UpdatedAt, source.FinalizedAt, source.Artifact));
    }
}
