using SharedKernel.Results;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Protects the origin that an approval and a finalization compare a revision with.</summary>
public sealed class CurrentDocumentOriginTests
{
    [Fact]
    public void A_template_without_an_approved_version_is_a_changed_template()
    {
        // Arrange
        var revision = TravelDocumentBuilder.Create().Latest();
        var templates = DocumentTemplateRegistry.Create([]).Value;

        // Act
        var origin = CurrentDocumentOrigin.Of(revision, revision.Origin.SourceVersion, templates);

        // Assert
        origin.Status.ShouldBe(ResultStatus.Conflict);
        origin.ErrorDetails.ShouldBe(DocumentErrors.TemplateChangedSinceDraft().ErrorDetails);
    }
}
