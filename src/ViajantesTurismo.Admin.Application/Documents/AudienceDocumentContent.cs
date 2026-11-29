using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>Validates audience document fields and assembles them, in template order, into draft content.</summary>
internal static class AudienceDocumentContent
{
    /// <summary>Creates draft content from classified field definitions, or the first field or template failure.</summary>
    /// <remarks>The traveler customers are those of the source booking; a tour document passes none.</remarks>
    public static Result<DocumentDraftContent> Create(
        DocumentTemplate template,
        IEnumerable<AudienceDocumentField> definitions,
        string sourceVersion,
        DocumentBrandingSnapshotValues branding,
        IReadOnlyList<Guid> travelerCustomerIds)
    {
        var fields = new List<DocumentField>();
        foreach (var (fieldId, label, value, classification, isEditable) in definitions)
        {
            var field = DocumentField.Create(fieldId, label, value, classification, isEditable);
            if (field.IsFailure)
            {
                return field.ConvertError<DocumentField, DocumentDraftContent>();
            }

            fields.Add(field.Value);
        }

        var arranged = template.Arrange(fields);
        if (arranged.IsFailure)
        {
            return arranged.ConvertError<IReadOnlyList<DocumentField>, DocumentDraftContent>();
        }

        return Result.Ok(new DocumentDraftContent(
            template.Id,
            template.Version,
            sourceVersion,
            arranged.Value,
            branding.Version,
            branding.BrandName,
            branding.LogoUri,
            branding.PrimaryColor,
            branding.AccentColor,
            branding.BackgroundColor,
            branding.TextColor,
            branding.HeadingFontFamily,
            branding.BodyFontFamily,
            branding.FooterText)
        {
            BrandingSourceRevision = branding.SourceRevision,
            TravelerCustomerIds = travelerCustomerIds
        });
    }
}
