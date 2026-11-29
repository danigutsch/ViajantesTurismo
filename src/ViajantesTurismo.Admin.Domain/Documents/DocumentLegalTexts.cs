namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// The in-code legal text versions that contract templates carry. A registered version never changes: new or revised
/// text, including counsel-approved text, is a new legal-text version carried by a new template version.
/// </summary>
/// <remarks>
/// Owner default, pending counsel review: the only registered text is an English placeholder for the Brazilian
/// jurisdiction. Every clause is marked <c>Pending counsel review</c> and is not approved for production customer use.
/// Portuguese (<c>pt-BR</c>) text is pending counsel, so no contract template is written in Portuguese yet.
/// </remarks>
public static class DocumentLegalTexts
{
    /// <summary>The ISO 3166-1 alpha-2 code of Brazil, the jurisdiction of the tour service contract.</summary>
    public const string BrazilJurisdiction = "BR";

    /// <summary>The version identifier of the English placeholder text of the tour service contract.</summary>
    public const string TourServiceContractEnglishVersion = "BR-en-placeholder-1";

    /// <summary>Gets the English placeholder legal text of the tour service contract, pending counsel review.</summary>
    public static DocumentLegalText TourServiceContractEnglish
    {
        get;
    } = Define(
        BrazilJurisdiction,
        DocumentTemplates.TourServiceContractLocale,
        TourServiceContractEnglishVersion,
        "Legal terms",
        DocumentLegalTextApprovalState.PlaceholderPendingCounselReview,
        [
            Placeholder("booking-and-payment", "Booking and payment", "the booking confirmation, price and payment terms"),
            Placeholder("cancellation-and-refunds", "Cancellation and refunds", "the cancellation, change and refund terms"),
            Placeholder("traveler-responsibilities", "Traveler responsibilities", "the traveler health, equipment and conduct terms"),
            Placeholder("liability", "Liability", "the liability and insurance terms"),
            Placeholder("personal-data", "Personal data", "the personal data processing terms"),
            Placeholder("governing-law", "Governing law", "the governing law and dispute resolution terms"),
        ]);

    private static DocumentLegalClause Placeholder(string id, string heading, string subject)
    {
        var clause = DocumentLegalClause.Create(
            id,
            heading,
            $"{DocumentLegalText.PendingCounselReviewStatus}: placeholder for {subject} of this contract. " +
            "This is not approved legal text and counsel-approved text replaces it before production use.");
        return clause.IsSuccess ? clause.Value : throw new InvalidOperationException($"The built-in legal clause '{id}' is invalid.");
    }

    private static DocumentLegalText Define(
        string jurisdiction,
        string locale,
        string version,
        string sectionHeading,
        DocumentLegalTextApprovalState approvalState,
        DocumentLegalClause[] clauses)
    {
        var legalText = DocumentLegalText.Create(jurisdiction, locale, version, sectionHeading, clauses, approvalState);
        return legalText.IsSuccess ? legalText.Value : throw new InvalidOperationException($"The built-in legal text '{version}' is invalid.");
    }
}
