using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// One required clause of a legal text version. Its text is fixed by the registered version, so a generated draft
/// carries it as a field that staff cannot edit.
/// </summary>
public sealed class DocumentLegalClause
{
    /// <summary>The prefix of the draft field identifier a clause is generated as.</summary>
    public const string FieldIdPrefix = "legal-clause-";

    private DocumentLegalClause(string id, string heading, string text)
    {
        Id = id;
        Heading = heading;
        Text = text;
    }

    /// <summary>Gets the stable lowercase clause identifier.</summary>
    public string Id
    {
        get;
    }

    /// <summary>Gets the draft field identifier the clause is generated as.</summary>
    public string FieldId => FieldIdPrefix + Id;

    /// <summary>Gets the rendered clause heading.</summary>
    public string Heading
    {
        get;
    }

    /// <summary>Gets the exact clause text.</summary>
    public string Text
    {
        get;
    }

    /// <summary>Creates a clause, or a validation failure for a malformed identifier, heading or text.</summary>
    /// <param name="id">The lowercase identifier made of ASCII letters, digits and hyphens.</param>
    /// <param name="heading">The rendered heading.</param>
    /// <param name="text">The exact clause text.</param>
    public static Result<DocumentLegalClause> Create(string id, string heading, string text)
    {
        if (string.IsNullOrEmpty(id) ||
            id.Length > DocumentLimits.MaxFieldIdLength - FieldIdPrefix.Length ||
            !id.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == '-'))
        {
            return DocumentErrors.InvalidValue("legalClauseId").ConvertError<DocumentLegalClause>();
        }

        if (string.IsNullOrWhiteSpace(heading) || heading.Length > DocumentLimits.MaxFieldLabelLength)
        {
            return DocumentErrors.InvalidValue("legalClauseHeading").ConvertError<DocumentLegalClause>();
        }

        if (string.IsNullOrWhiteSpace(text) || text.Length > DocumentLimits.MaxLegalClauseTextLength)
        {
            return DocumentErrors.InvalidValue("legalClauseText").ConvertError<DocumentLegalClause>();
        }

        return Result.Ok(new DocumentLegalClause(id, heading, text));
    }

    /// <summary>Creates the public, non-editable document field that carries this clause.</summary>
    internal DocumentContentField CreateField() =>
        new(FieldId, Heading, Text, DocumentPrivacyClassification.Public, IsEditable: false);
}
