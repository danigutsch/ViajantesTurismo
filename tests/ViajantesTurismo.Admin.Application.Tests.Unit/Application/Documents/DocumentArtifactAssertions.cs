using System.Text;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Assertions on the sealed artifact of a revision.</summary>
internal static class DocumentArtifactAssertions
{
    /// <summary>Asserts that the revision holds an artifact and returns it as HTML.</summary>
    public static string ShouldHaveArtifactHtml(this TravelDocument document, Guid revisionId)
    {
        var content = document.GetFacts(revisionId).ShouldNotBeNull().CopyArtifactContent().ShouldNotBeNull();
        return Encoding.UTF8.GetString(content.Span);
    }
}
