using SharedKernel.DocumentRendering;
using SharedKernel.Results;
using ViajantesTurismo.Admin.Domain.Documents;
using DomainPrivacy = ViajantesTurismo.Admin.Domain.Documents.DocumentPrivacyClassification;
using RenderField = SharedKernel.DocumentRendering.DocumentField;
using RenderPrivacy = SharedKernel.DocumentRendering.DocumentPrivacyClassification;

namespace ViajantesTurismo.Admin.Application.Documents;

/// <summary>
/// Maps the travel-contract draft to the reusable deterministic HTML renderer.
/// </summary>
internal static class DocumentArtifactRenderer
{
    /// <summary>
    /// Renders deterministic HTML in the locale, title and section heading of the registered template version the
    /// document was generated from, within the finalized artifact limit, or returns a validation error.
    /// </summary>
    public static Result<byte[]> Render(DocumentDraft document, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);

        var template = DocumentTemplates.Registry.Find(document.TemplateId, document.TemplateVersion);
        if (template is null)
        {
            return DocumentErrors.TemplateChangedSinceDraft().ConvertError<byte[]>();
        }

        RenderField[] fields = [
            .. document.Fields
                .OrderBy(field => field.SortOrder)
                .Select(field => new RenderField(field.Label, field.RenderedValue, MapPrivacy(field.PrivacyClassification))),
        ];
        var request = new DocumentRenderRequest(
            template.Locale,
            template.Title,
            [new DocumentSection(template.SectionHeading, fields)],
            new DocumentBrandingSnapshot(
                document.BrandingVersion,
                document.BrandingName,
                RasterDataLogo.From(document.BrandingLogoUri),
                document.BrandingPrimaryColor,
                document.BrandingAccentColor,
                document.BrandingBackgroundColor,
                document.BrandingTextColor,
                document.BrandingHeadingFontFamily,
                document.BrandingBodyFontFamily,
                document.BrandingFooterText));

        try
        {
            return Result.Ok(HtmlDocumentRenderer.Render(request, DocumentLimits.MaxFinalizedArtifactBytes, ct));
        }
        catch (InvalidDataException)
        {
            return DocumentErrors.ArtifactContentTooLarge().ConvertError<byte[]>();
        }
    }

    private static RenderPrivacy MapPrivacy(DomainPrivacy classification) => classification switch
    {
        DomainPrivacy.Public => RenderPrivacy.Public,
        DomainPrivacy.Operational => RenderPrivacy.Operational,
        DomainPrivacy.PersonalData => RenderPrivacy.PersonalData,
        DomainPrivacy.SensitivePersonalData => RenderPrivacy.SensitivePersonalData,
        _ => throw new InvalidOperationException($"Unsupported document privacy classification: {classification}."),
    };
}
