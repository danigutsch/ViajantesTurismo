using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>A new travel document and its only revision.</summary>
/// <param name="Document">The document.</param>
/// <param name="Revision">The first revision.</param>
internal sealed record FirstRevisionScenario(TravelDocument Document, DocumentRevision Revision)
{
    /// <summary>Creates a document whose first revision is still a draft.</summary>
    public static FirstRevisionScenario Draft()
    {
        var document = TravelDocumentBuilder.Create();
        return new FirstRevisionScenario(document, document.Lineage.Revisions.Single());
    }

    /// <summary>Creates a document whose first revision is finalized with the given artifact.</summary>
    /// <param name="content">The finalized artifact.</param>
    public static FirstRevisionScenario Finalized(byte[] content)
    {
        var scenario = Draft();
        DocumentFinalizationTestData.Finalize(scenario.Document, scenario.Revision.Id, content);
        return scenario;
    }
}
