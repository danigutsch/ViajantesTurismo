using ViajantesTurismo.Admin.Contracts.Application;

namespace ViajantesTurismo.AppHost.Tests.Admin.Api.Documents;

/// <summary>Assertions on a document read through the API tests.</summary>
internal static class DocumentShouldExtensions
{
    /// <summary>Asserts that the document is in the status and has no finalized artifact.</summary>
    public static void ShouldHaveStatusWithoutFinalizedArtifact(this GetDocumentDto document, DocumentStatusDto status)
    {
        document.Status.ShouldBe(status);
        document.HasFinalizedArtifact.ShouldBeFalse();
    }
}
