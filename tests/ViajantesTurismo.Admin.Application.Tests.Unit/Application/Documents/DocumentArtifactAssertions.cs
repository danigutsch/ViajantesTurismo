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

    /// <summary>Asserts that the rendered HTML states the legal text version, its clause set hash and the clause wording.</summary>
    public static void ShouldStateLegalText(this string html, string version, string clauseSetSha256, string wording)
    {
        html.ShouldContain(version, StringComparison.Ordinal);
        html.ShouldContain(clauseSetSha256, StringComparison.Ordinal);
        html.ShouldContain(wording, StringComparison.Ordinal);
    }
}
