using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Reads the fields of generated content that staff review, without the legal text evidence.</summary>
internal static class DocumentContentFields
{
    /// <summary>Gets the reviewed fields in the order of the document.</summary>
    public static IReadOnlyList<DocumentContentField> ReviewedFields(this DocumentContent content) =>
        [.. content.Sections.SelectMany(section => section.Fields).Where(field => !DocumentLegalText.IsEvidenceField(field.Id))];

    /// <summary>Gets the reviewed fields of the latest revision in the order of the document.</summary>
    public static IReadOnlyList<DocumentContentField> ReviewedFields(this TravelDocument document) => document.Latest().Content.ReviewedFields();
}
