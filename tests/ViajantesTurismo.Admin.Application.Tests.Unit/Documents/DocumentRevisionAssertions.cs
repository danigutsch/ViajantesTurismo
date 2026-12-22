using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Assertions on document revisions.</summary>
internal static class DocumentRevisionAssertions
{
    /// <summary>Asserts that the revision is voided for the given reason.</summary>
    /// <param name="revision">The revision.</param>
    /// <param name="reason">The expected reason.</param>
    public static void ShouldBeVoided(this DocumentRevision revision, DocumentVoidReason reason)
    {
        revision.Status.ShouldBe(DocumentLifecycleStatus.Voided);
        revision.VoidReason.ShouldBe(reason.ToString());
    }
}
