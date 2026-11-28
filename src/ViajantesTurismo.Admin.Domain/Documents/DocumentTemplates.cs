namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// The in-code registry of document template versions. To change a template, register a new version and retire the
/// old one: drafts generated from a retired version are rejected at approval and finalization and must be regenerated,
/// while finalized artifacts keep the version they were rendered from.
/// </summary>
public static class DocumentTemplates
{
    /// <summary>Identifier of the tour service contract template.</summary>
    public const string TourServiceContractId = "tour-service-contract";

    /// <summary>Current version of the tour service contract template.</summary>
    public const string TourServiceContractVersion = "1";

    /// <summary>The locale the tour service contract template declares; it is the only locale it is written in.</summary>
    public const string TourServiceContractLocale = "en";

    /// <summary>Gets the approved tour service contract template version.</summary>
    public static DocumentTemplate TourServiceContract
    {
        get;
    } = Define(
        TourServiceContractId,
        TourServiceContractVersion,
        "tour service contract",
        DocumentType.BookingConfirmationContract,
        DocumentAudience.Customer,
        TourServiceContractLocale,
        "Tour service contract",
        "Contract details",
        [
            "booking-reference",
            "primary-traveler-name",
            "primary-traveler-bike-type",
            "companion-traveler-1-name",
            "companion-traveler-1-bike-type",
            "tour-name",
            "tour-dates",
            "included-services",
            "total-price",
            "payment-status",
            "greeting",
            "trip-note",
            "support-contact",
        ]);

    /// <summary>Gets the registry holding every registered template version.</summary>
    public static DocumentTemplateRegistry Registry
    {
        get;
    } = DocumentTemplateRegistry.Create([TourServiceContract]).Value;

    /// <summary>Checks that a template version is the registered current version of that template.</summary>
    /// <param name="templateId">The template identifier.</param>
    /// <param name="templateVersion">The template version to check.</param>
    /// <returns><see langword="true"/> when the template is registered and the version is current.</returns>
    public static bool IsCurrent(string templateId, string templateVersion) => Registry.IsCurrent(templateId, templateVersion);

    private static DocumentTemplate Define(
        string id,
        string version,
        string name,
        DocumentType documentType,
        DocumentAudience audience,
        string locale,
        string title,
        string sectionHeading,
        string[] fieldOrder)
    {
        var template = DocumentTemplate.Create(
            id, version, name, documentType, audience, locale, title, sectionHeading, fieldOrder, DocumentTemplateApprovalState.Approved);
        return template.IsSuccess
            ? template.Value
            : throw new InvalidOperationException($"The built-in document template '{id}' version {version} is invalid.");
    }
}
