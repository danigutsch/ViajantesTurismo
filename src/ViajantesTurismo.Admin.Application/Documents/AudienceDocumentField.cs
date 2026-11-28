using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Defines one classified field of a partner or tour-presentation document before validation.</summary>
/// <param name="FieldId">The stable field identifier declared by the template.</param>
/// <param name="Label">The rendered label.</param>
/// <param name="Value">The generated value.</param>
/// <param name="Classification">The privacy classification.</param>
/// <param name="IsEditable">Whether staff may override the value.</param>
internal readonly record struct AudienceDocumentField(
    string FieldId,
    string Label,
    string Value,
    DocumentPrivacyClassification Classification,
    bool IsEditable);
