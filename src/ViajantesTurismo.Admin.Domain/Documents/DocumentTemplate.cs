using System.Globalization;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// One immutable, registered version of a document template: its identity, the document it produces, the audience it
/// is written for, the only locale it is written in, the order of its fields, its approval state and, for a contract,
/// the legal text it carries.
/// </summary>
public sealed class DocumentTemplate
{
    private const int MaxLocaleSubtagLength = 8;

    private DocumentTemplate(
        string id,
        string version,
        int versionNumber,
        string name,
        DocumentType documentType,
        DocumentAudience audience,
        string locale,
        string title,
        string sectionHeading,
        IReadOnlyList<string> fieldOrder,
        DocumentTemplateApprovalState approvalState,
        DocumentLegalText? legalText)
    {
        Id = id;
        Version = version;
        VersionNumber = versionNumber;
        Name = name;
        DocumentType = documentType;
        Audience = audience;
        Locale = locale;
        Title = title;
        SectionHeading = sectionHeading;
        FieldOrder = fieldOrder;
        ApprovalState = approvalState;
        LegalText = legalText;
    }

    /// <summary>Gets the stable template identifier stamped on every draft.</summary>
    public string Id
    {
        get;
    }

    /// <summary>Gets the positive integer version stamped on every draft.</summary>
    public string Version
    {
        get;
    }

    /// <summary>Gets the numeric value of <see cref="Version"/>, used to select the highest approved version.</summary>
    public int VersionNumber
    {
        get;
    }

    /// <summary>Gets the lowercase name used in staff-facing validation messages.</summary>
    public string Name
    {
        get;
    }

    /// <summary>Gets the document type this template produces.</summary>
    public DocumentType DocumentType
    {
        get;
    }

    /// <summary>Gets the audience this template is written for.</summary>
    public DocumentAudience Audience
    {
        get;
    }

    /// <summary>Gets the only locale this template version is written in.</summary>
    public string Locale
    {
        get;
    }

    /// <summary>Gets the rendered document title.</summary>
    public string Title
    {
        get;
    }

    /// <summary>Gets the heading of the rendered field section.</summary>
    public string SectionHeading
    {
        get;
    }

    /// <summary>Gets every field identifier the template declares, in rendering order.</summary>
    public IReadOnlyList<string> FieldOrder
    {
        get;
    }

    /// <summary>Gets the approval state of this version.</summary>
    public DocumentTemplateApprovalState ApprovalState
    {
        get;
    }

    /// <summary>
    /// Gets the legal text this version carries, written in its locale, or <see langword="null"/> when it carries none.
    /// A contract generated from the version carries every clause as a field that staff cannot edit.
    /// </summary>
    public DocumentLegalText? LegalText
    {
        get;
    }

    /// <summary>Gets whether this version is approved and so may generate new drafts.</summary>
    public bool IsApproved => ApprovalState == DocumentTemplateApprovalState.Approved;

    /// <summary>Creates a template version, or a validation failure for malformed metadata.</summary>
    /// <param name="id">The stable template identifier.</param>
    /// <param name="version">The positive integer version.</param>
    /// <param name="name">The lowercase name used in validation messages.</param>
    /// <param name="documentType">The document type the template produces.</param>
    /// <param name="audience">The audience the template is written for.</param>
    /// <param name="locale">The only locale the version is written in.</param>
    /// <param name="title">The rendered document title.</param>
    /// <param name="sectionHeading">The rendered field section heading.</param>
    /// <param name="fieldOrder">The distinct field identifiers in rendering order.</param>
    /// <param name="approvalState">The approval state of the version.</param>
    /// <param name="legalText">
    /// The legal text the version carries, written in its locale and with clause fields the field order does not
    /// declare, or <see langword="null"/> when it carries none.
    /// </param>
    public static Result<DocumentTemplate> Create(
        string id,
        string version,
        string name,
        DocumentType documentType,
        DocumentAudience audience,
        string locale,
        string title,
        string sectionHeading,
        IEnumerable<string> fieldOrder,
        DocumentTemplateApprovalState approvalState,
        DocumentLegalText? legalText = null)
    {
        ArgumentNullException.ThrowIfNull(fieldOrder);

        if (string.IsNullOrWhiteSpace(id) || id.Length > DocumentLimits.MaxTemplateIdLength)
        {
            return DocumentErrors.InvalidValue("templateId").ConvertError<DocumentTemplate>();
        }

        if (string.IsNullOrEmpty(version) ||
            version.Length > DocumentLimits.MaxTemplateVersionLength ||
            !version.All(char.IsAsciiDigit) ||
            !int.TryParse(version, NumberStyles.None, CultureInfo.InvariantCulture, out var versionNumber) ||
            versionNumber <= 0 ||
            !string.Equals(version, versionNumber.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal))
        {
            return DocumentErrors.InvalidValue("templateVersion").ConvertError<DocumentTemplate>();
        }

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(sectionHeading))
        {
            return DocumentErrors.ValueRequired("templateName").ConvertError<DocumentTemplate>();
        }

        if (!Enum.IsDefined(documentType) || !Enum.IsDefined(audience) || !Enum.IsDefined(approvalState))
        {
            return DocumentErrors.InvalidValue("templateMetadata").ConvertError<DocumentTemplate>();
        }

        if (!IsLanguageTag(locale))
        {
            return DocumentErrors.InvalidValue("templateLocale").ConvertError<DocumentTemplate>();
        }

        string[] fields = [.. fieldOrder];
        if (fields.Length == 0 ||
            fields.Any(field => string.IsNullOrWhiteSpace(field) || field.Length > DocumentLimits.MaxFieldIdLength) ||
            fields.Distinct(StringComparer.Ordinal).Count() != fields.Length)
        {
            return DocumentErrors.InvalidValue("templateFieldOrder").ConvertError<DocumentTemplate>();
        }

        // Legal text is written in one language like its template, and its clause fields are never declared fields.
        if (legalText is not null &&
            (!string.Equals(legalText.Locale, locale, StringComparison.OrdinalIgnoreCase) || fields.Any(legalText.DeclaresField)))
        {
            return DocumentErrors.InvalidValue("templateLegalText").ConvertError<DocumentTemplate>();
        }

        return Result.Ok(new DocumentTemplate(
            id,
            version,
            versionNumber,
            name,
            documentType,
            audience,
            locale,
            title,
            sectionHeading,
            Array.AsReadOnly(fields),
            approvalState,
            legalText));
    }

    /// <summary>
    /// Creates the required clause fields of a contract generated from this version: public fields in clause order that
    /// staff cannot edit. Generation is refused when the version carries no legal text approved for generation in its
    /// jurisdiction and locale.
    /// </summary>
    /// <returns>The clause fields, or a validation failure when no approved legal text exists.</returns>
    public Result<IReadOnlyList<DocumentField>> CreateLegalClauseFields()
    {
        if (LegalText is not { IsApprovedForGeneration: true } legalText)
        {
            return DocumentErrors.LegalTextNotApproved(Name, LegalText?.Jurisdiction, Locale)
                .ConvertError<IReadOnlyList<DocumentField>>();
        }

        return Result.Ok<IReadOnlyList<DocumentField>>([.. legalText.Clauses.Select(clause => clause.CreateField())]);
    }

    /// <summary>
    /// Selects the locale a document is generated in. An omitted locale uses the declared locale; a requested locale
    /// must name the locale this version is written in, because no other language is substituted for it.
    /// </summary>
    /// <param name="requestedLocale">The requested language tag, or <see langword="null"/> when none was requested.</param>
    /// <returns>The declared locale, or a validation failure for a malformed or unavailable locale.</returns>
    public Result<string> SelectLocale(string? requestedLocale)
    {
        if (requestedLocale is null)
        {
            return Result.Ok(Locale);
        }

        if (!IsLanguageTag(requestedLocale))
        {
            return DocumentErrors.LocaleInvalid().ConvertError<string>();
        }

        // Language tags compare case-insensitively; "en" and "EN" name the same locale.
        return string.Equals(requestedLocale, Locale, StringComparison.OrdinalIgnoreCase)
            ? Result.Ok(Locale)
            : DocumentErrors.TemplateLocaleUnavailable(Name, requestedLocale).ConvertError<string>();
    }

    /// <summary>
    /// Orders generated fields by the template's field order. A field the template does not declare is rejected, and a
    /// declared field that is absent, such as a companion field set for a booking without a companion, is skipped.
    /// </summary>
    /// <param name="fields">The generated fields.</param>
    /// <returns>The fields in template order, or a validation failure naming an undeclared field.</returns>
    public Result<IReadOnlyList<DocumentField>> Arrange(IEnumerable<DocumentField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        var positions = new Dictionary<string, int>(FieldOrder.Count, StringComparer.Ordinal);
        for (var index = 0; index < FieldOrder.Count; index++)
        {
            positions[FieldOrder[index]] = index;
        }

        var ordered = new List<(int Position, DocumentField Field)>();
        foreach (var field in fields)
        {
            if (!positions.TryGetValue(field.FieldId, out var position))
            {
                return DocumentErrors.FieldNotInTemplate(field.FieldId).ConvertError<IReadOnlyList<DocumentField>>();
            }

            ordered.Add((position, field));
        }

        return Result.Ok<IReadOnlyList<DocumentField>>([.. ordered.OrderBy(entry => entry.Position).Select(entry => entry.Field)]);
    }

    /// <summary>Checks that a value is a bounded language tag of letter or digit subtags joined by hyphens.</summary>
    internal static bool IsLanguageTag(string? value)
    {
        if (string.IsNullOrEmpty(value) || value.Length > DocumentLimits.MaxLocaleLength)
        {
            return false;
        }

        foreach (var subtag in value.Split('-'))
        {
            if (subtag.Length is 0 or > MaxLocaleSubtagLength || !subtag.All(char.IsAsciiLetterOrDigit))
            {
                return false;
            }
        }

        return true;
    }
}
