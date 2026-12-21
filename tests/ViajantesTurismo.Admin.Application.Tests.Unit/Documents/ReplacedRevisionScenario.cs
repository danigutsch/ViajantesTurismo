using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>A document whose finalized first revision has a draft that replaces it.</summary>
/// <param name="Document">The document.</param>
/// <param name="First">The revision that was finalized with an older artifact.</param>
/// <param name="Second">The draft that replaces it.</param>
internal sealed record ReplacedRevisionScenario(TravelDocument Document, DocumentRevision First, DocumentRevision Second)
{
    /// <summary>Creates the document with its finalized revision and the replacing draft.</summary>
    public static ReplacedRevisionScenario Create()
    {
        var document = TravelDocumentBuilder.Create();
        var first = document.Lineage.Revisions.ShouldHaveSingleItem();
        DocumentFinalizationTestData.Finalize(document, first.Id, "older artifact"u8.ToArray());
        return new(document, first, DocumentFinalizationTestData.AddRevision(document, first.Id));
    }
}
