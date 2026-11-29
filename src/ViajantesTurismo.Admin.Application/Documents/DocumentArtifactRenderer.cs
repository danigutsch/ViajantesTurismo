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
    private const string LegalTextEvidenceHeading = "Legal text evidence";

    /// <summary>
    /// Renders deterministic HTML from the built-in template registry, within the finalized artifact limit, or returns a
    /// validation error.
    /// </summary>
    public static Result<byte[]> Render(DocumentDraft document, CancellationToken ct) =>
        Render(document, DocumentTemplates.Registry, ct);

    /// <summary>
    /// Renders deterministic HTML in the locale, title and section heading of the registered template version the
    /// document was generated from, within the finalized artifact limit, or returns a validation error. A version that
    /// carries legal text renders its required clauses from that version, never from staff-editable fields, followed by
    /// the evidence of the template, jurisdiction, legal-text version, clause set and review status.
    /// </summary>
    public static Result<byte[]> Render(DocumentDraft document, DocumentTemplateRegistry templates, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(templates);

        var template = templates.Find(document.TemplateId, document.TemplateVersion);
        if (template is null)
        {
            return DocumentErrors.TemplateChangedSinceDraft().ConvertError<byte[]>();
        }

        var legalText = template.LegalText;
        RenderField[] fields = [
            .. document.Fields
                .Where(field => legalText is null || !legalText.DeclaresField(field.FieldId))
                .OrderBy(field => field.SortOrder)
                .Select(field => new RenderField(field.Label, field.RenderedValue, MapPrivacy(field.PrivacyClassification))),
        ];
        DocumentSection[] sections = legalText is null
            ? [new DocumentSection(template.SectionHeading, fields)]
            : [new DocumentSection(template.SectionHeading, fields), LegalTermsSection(legalText), LegalTextEvidenceSection(template, legalText)];
        var request = new DocumentRenderRequest(
            template.Locale,
            template.Title,
            sections,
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

    private static DocumentSection LegalTermsSection(DocumentLegalText legalText) => new(
        legalText.SectionHeading,
        [.. legalText.Clauses.Select(clause => new RenderField(clause.Heading, clause.Text, RenderPrivacy.Public))]);

    // The evidence labels are English until counsel supplies translated text for another locale.
    private static DocumentSection LegalTextEvidenceSection(DocumentTemplate template, DocumentLegalText legalText) => new(
        LegalTextEvidenceHeading,
        [
            new RenderField("Template", $"{template.Id} version {template.Version}", RenderPrivacy.Operational),
            new RenderField("Jurisdiction", legalText.Jurisdiction, RenderPrivacy.Operational),
            new RenderField("Legal text version", legalText.Version, RenderPrivacy.Operational),
            new RenderField("Legal review status", legalText.ReviewStatus, RenderPrivacy.Operational),
            new RenderField("Clause set", string.Join(", ", legalText.Clauses.Select(clause => clause.Id)), RenderPrivacy.Operational),
            new RenderField("Clause set SHA-256", legalText.ClauseSetSha256, RenderPrivacy.Operational),
        ]);

    private static RenderPrivacy MapPrivacy(DomainPrivacy classification) => classification switch
    {
        DomainPrivacy.Public => RenderPrivacy.Public,
        DomainPrivacy.Operational => RenderPrivacy.Operational,
        DomainPrivacy.PersonalData => RenderPrivacy.PersonalData,
        DomainPrivacy.SensitivePersonalData => RenderPrivacy.SensitivePersonalData,
        _ => throw new InvalidOperationException($"Unsupported document privacy classification: {classification}."),
    };
}
