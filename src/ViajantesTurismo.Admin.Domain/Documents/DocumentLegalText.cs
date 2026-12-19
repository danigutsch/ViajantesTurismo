using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// One immutable legal text version of a contract template: the jurisdiction and locale it is written for, its
/// version identifier, its approval state and its required clauses in rendering order. A finalized contract records
/// the version and the digest of the exact clause set it was rendered with.
/// </summary>
public sealed class DocumentLegalText
{
    /// <summary>The review status rendered for text that may not generate contracts.</summary>
    public const string NotApprovedStatus = "Not approved";

    /// <summary>The review status rendered for placeholder text that counsel has not reviewed.</summary>
    public const string PendingCounselReviewStatus = "Pending counsel review";

    /// <summary>The review status rendered for counsel-approved text.</summary>
    public const string CounselApprovedStatus = "Counsel approved";

    private const int JurisdictionLength = 2;

    // The evidence labels are English until counsel supplies translated text for another locale.
    private const string EvidenceHeading = "Legal text evidence";

    private const string EvidenceFieldIdPrefix = "legal-evidence-";

    private DocumentLegalText(
        string jurisdiction,
        string locale,
        string version,
        string sectionHeading,
        IReadOnlyList<DocumentLegalClause> clauses,
        DocumentLegalTextApprovalState approvalState,
        string clauseSetSha256)
    {
        Jurisdiction = jurisdiction;
        Locale = locale;
        Version = version;
        SectionHeading = sectionHeading;
        Clauses = clauses;
        ApprovalState = approvalState;
        ClauseSetSha256 = clauseSetSha256;
    }

    /// <summary>Gets the ISO 3166-1 alpha-2 code of the jurisdiction the text is written for, such as <c>BR</c>.</summary>
    public string Jurisdiction
    {
        get;
    }

    /// <summary>Gets the language tag the text is written in.</summary>
    public string Locale
    {
        get;
    }

    /// <summary>Gets the legal-text version identifier recorded in finalized artifacts.</summary>
    public string Version
    {
        get;
    }

    /// <summary>Gets the heading of the rendered legal terms section.</summary>
    public string SectionHeading
    {
        get;
    }

    /// <summary>Gets the required clauses in rendering order.</summary>
    public IReadOnlyList<DocumentLegalClause> Clauses
    {
        get;
    }

    /// <summary>Gets the approval state of the text.</summary>
    public DocumentLegalTextApprovalState ApprovalState
    {
        get;
    }

    /// <summary>
    /// Gets the lowercase hexadecimal SHA-256 digest of the clause identifiers, headings and text in order, which
    /// identifies the exact clause set a finalized artifact was rendered with.
    /// </summary>
    public string ClauseSetSha256
    {
        get;
    }

    /// <summary>Gets whether the text may generate contracts: an approved placeholder or counsel-approved text.</summary>
    public bool IsApprovedForGeneration => ApprovalState is
        DocumentLegalTextApprovalState.PlaceholderPendingCounselReview or DocumentLegalTextApprovalState.CounselApproved;

    /// <summary>Gets the review status recorded in finalized artifacts.</summary>
    public string ReviewStatus => ApprovalState switch
    {
        DocumentLegalTextApprovalState.CounselApproved => CounselApprovedStatus,
        DocumentLegalTextApprovalState.PlaceholderPendingCounselReview => PendingCounselReviewStatus,
        _ => NotApprovedStatus,
    };

    /// <summary>Creates a legal text version, or a validation failure for malformed metadata or clauses.</summary>
    /// <param name="jurisdiction">The ISO 3166-1 alpha-2 jurisdiction code in uppercase.</param>
    /// <param name="locale">The language tag the text is written in.</param>
    /// <param name="version">The version identifier made of ASCII letters, digits, dots and hyphens.</param>
    /// <param name="sectionHeading">The heading of the rendered legal terms section.</param>
    /// <param name="clauses">The distinct required clauses in rendering order.</param>
    /// <param name="approvalState">The approval state of the text.</param>
    public static Result<DocumentLegalText> Create(
        string jurisdiction,
        string locale,
        string version,
        string sectionHeading,
        IEnumerable<DocumentLegalClause> clauses,
        DocumentLegalTextApprovalState approvalState)
    {
        ArgumentNullException.ThrowIfNull(clauses);

        if (jurisdiction is not { Length: JurisdictionLength } || !jurisdiction.All(char.IsAsciiLetterUpper))
        {
            return DocumentErrors.InvalidValue("legalTextJurisdiction").ConvertError<DocumentLegalText>();
        }

        if (!DocumentTemplate.IsLanguageTag(locale))
        {
            return DocumentErrors.InvalidValue("legalTextLocale").ConvertError<DocumentLegalText>();
        }

        if (string.IsNullOrEmpty(version) ||
            version.Length > DocumentLimits.MaxLegalTextVersionLength ||
            !version.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-'))
        {
            return DocumentErrors.InvalidValue("legalTextVersion").ConvertError<DocumentLegalText>();
        }

        if (string.IsNullOrWhiteSpace(sectionHeading) || sectionHeading.Length > DocumentLimits.MaxFieldLabelLength)
        {
            return DocumentErrors.InvalidValue("legalTextHeading").ConvertError<DocumentLegalText>();
        }

        DocumentLegalClause[] entries = [.. clauses];
        if (entries.Length == 0 || entries.DistinctBy(clause => clause.Id, StringComparer.Ordinal).Count() != entries.Length)
        {
            return DocumentErrors.InvalidValue("legalTextClauses").ConvertError<DocumentLegalText>();
        }

        if (!Enum.IsDefined(approvalState))
        {
            return DocumentErrors.InvalidValue("legalTextApprovalState").ConvertError<DocumentLegalText>();
        }

        return Result.Ok(new DocumentLegalText(
            jurisdiction, locale, version, sectionHeading, Array.AsReadOnly(entries), approvalState, ComputeClauseSetSha256(entries)));
    }

    /// <summary>Checks whether a draft field identifier is one of this text's clause fields.</summary>
    /// <param name="fieldId">The draft field identifier.</param>
    /// <returns><see langword="true"/> when the field carries one of the clauses.</returns>
    public bool DeclaresField(string fieldId) =>
        Clauses.Any(clause => string.Equals(clause.FieldId, fieldId, StringComparison.Ordinal));

    /// <summary>Checks whether a field records which legal text a document used, rather than a part of the document staff review.</summary>
    /// <param name="fieldId">The document field identifier.</param>
    /// <returns>Whether the field is legal text evidence.</returns>
    public static bool IsEvidenceField(string fieldId)
    {
        ArgumentNullException.ThrowIfNull(fieldId);
        return fieldId.StartsWith(EvidenceFieldIdPrefix, StringComparison.Ordinal);
    }

    /// <summary>Creates the section with the clauses in order.</summary>
    internal DocumentContentSection CreateTerms() => new(SectionHeading, Clauses.Select(static clause => clause.CreateField()));

    /// <summary>Creates the section that names the template and the exact legal text of a document.</summary>
    internal DocumentContentSection CreateEvidence(string templateId, string templateVersion) => new(
        EvidenceHeading,
        [
            Evidence("template", "Template", $"{templateId} version {templateVersion}"),
            Evidence("jurisdiction", "Jurisdiction", Jurisdiction),
            Evidence("version", "Legal text version", Version),
            Evidence("review-status", "Legal review status", ReviewStatus),
            Evidence("clause-set", "Clause set", string.Join(", ", Clauses.Select(static clause => clause.Id))),
            Evidence("clause-set-sha256", "Clause set SHA-256", ClauseSetSha256),
        ]);

    private static DocumentContentField Evidence(string name, string label, string value) =>
        new(EvidenceFieldIdPrefix + name, label, value, DocumentPrivacyClassification.Operational, IsEditable: false);

    private static string ComputeClauseSetSha256(DocumentLegalClause[] clauses)
    {
        // WHY: Each value is length-prefixed, so no clause text can make two different clause sets encode alike.
        var canonical = new StringBuilder();
        foreach (var clause in clauses)
        {
            foreach (var value in (ReadOnlySpan<string>)[clause.Id, clause.Heading, clause.Text])
            {
                canonical.Append(value.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(value);
            }
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString())));
    }
}
