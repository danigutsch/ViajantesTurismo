using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Creates expected generated-document failures.
/// </summary>
public static class DocumentErrors
{
    private static readonly string LocaleInvalidMessage =
        $"locale must be a language tag of at most {DocumentLimits.MaxLocaleLength} letters, digits, or hyphens.";

    /// <summary>Returns a document-not-found failure.</summary>
    public static Result DocumentNotFound() => Result.NotFound(detail: "Document was not found.");

    /// <summary>Returns a failure for a booking that cannot produce a customer-facing document draft.</summary>
    public static Result BookingIsNotAccepted() => Result.Conflict(
        detail: "A customer-facing document draft requires a confirmed or completed booking.");

    /// <summary>Returns a conflict when the source data changed after the draft was generated.</summary>
    public static Result SourceChangedSinceDraft() => Result.Conflict(
        detail: "The source data changed after this draft was generated. Regenerate the draft and review it again.");

    /// <summary>Returns a conflict when the template changed after the draft was generated.</summary>
    public static Result TemplateChangedSinceDraft() => Result.Conflict(
        detail: "The document template changed after this draft was generated. Regenerate the draft and review it again.");

    /// <summary>Returns a conflict when approval is attempted before a reviewer acknowledged source or template changes.</summary>
    public static Result ManualReviewRequired() => Result.Conflict(
        detail: "The source data or template changed since the replaced revision. Acknowledge the changes before approving.");

    /// <summary>Returns a conflict when there are no source or template changes awaiting acknowledgement.</summary>
    public static Result NoManualReviewPending() => Result.Conflict(
        detail: "No source or template changes await acknowledgement.");

    /// <summary>Returns an unclassified-field failure.</summary>
    public static Result UnclassifiedField(string fieldId) => Result.Invalid(
        detail: $"Document field '{fieldId}' must have a privacy classification.",
        field: "fields",
        message: "Document fields must be classified.");

    /// <summary>Returns a secret-field failure.</summary>
    public static Result SecretFieldCannotBeRendered(string fieldId) => Result.Invalid(
        detail: $"Document field '{fieldId}' contains secret material and cannot be rendered.",
        field: "fields",
        message: "Secret document fields cannot be rendered.");

    /// <summary>Returns a non-editable-field failure.</summary>
    public static Result FieldIsNotEditable(string fieldId) => Result.Conflict(
        detail: $"Document field '{fieldId}' is not editable.");

    /// <summary>Returns an unknown-field failure.</summary>
    public static Result FieldNotFound() => Result.NotFound(
        detail: "The requested document field was not found.");

    /// <summary>Returns a duplicate-field failure.</summary>
    public static Result DuplicateFieldId(string fieldId) => Result.Invalid(
        detail: $"Document field '{fieldId}' is duplicated.",
        field: "fields",
        message: "Document field identifiers must be unique.");

    /// <summary>Returns an invalid document-state transition failure.</summary>
    public static Result InvalidStatusTransition(DocumentStatus current, DocumentStatus target) => Result.Conflict(
        detail: $"Cannot transition document from {current} to {target}.");

    /// <summary>Returns an immutable-document failure.</summary>
    public static Result DocumentIsImmutable(DocumentStatus status) => Result.Conflict(
        detail: $"A {status} document revision is immutable.");

    /// <summary>Returns an unknown-void-reason failure.</summary>
    public static Result VoidReasonInvalid() => Result.Invalid(
        detail: "A known reason code is required to void a document.",
        field: "reason",
        message: "A known void reason is required.");

    /// <summary>Returns an invalid artifact-content failure.</summary>
    public static Result ArtifactContentRequired() => Result.Invalid(
        detail: "Finalized artifact content is required.",
        field: "artifact",
        message: "Artifact content is required.");

    /// <summary>Returns the validation failure for an artifact above the finalization limit.</summary>
    public static Result ArtifactContentTooLarge() => Result.Invalid(
        detail: "The finalized artifact exceeds the size limit.",
        field: "artifact",
        message: "Artifact content exceeds the maximum size.");

    /// <summary>Returns a failure when a document has no sealed artifact available for download.</summary>
    public static Result FinalizedArtifactNotAvailable() => Result.Conflict(
        detail: "A finalized document artifact is not available.");

    /// <summary>Returns a conflict when a concurrent request changed the document revision.</summary>
    public static Result DocumentChangedByAnotherRequest() => Result.Conflict(
        detail: "The document was changed by another request. Reload and retry.");

    /// <summary>Returns a conflict when a newer revision already replaced the revision being regenerated.</summary>
    public static Result RevisionAlreadyReplaced() => Result.Conflict(
        detail: "A newer revision already replaced this document revision. Regenerate the current revision.");

    /// <summary>Returns a conflict when a document revision lineage key already exists.</summary>
    public static Result DocumentRevisionAlreadyExists() => Result.Conflict(
        detail: "A document revision already exists for this booking. Reload and retry.");

    /// <summary>Returns the validation failure for a requested locale that is not a bounded language tag.</summary>
    public static Result LocaleInvalid() => Result.Invalid(
        detail: LocaleInvalidMessage,
        field: "locale",
        message: LocaleInvalidMessage);

    /// <summary>Returns the validation failure for a well-formed locale a template is not written in.</summary>
    /// <param name="templateName">The lowercase template name, such as <c>tour service contract</c>.</param>
    /// <param name="locale">The requested, well-formed language tag.</param>
    public static Result TemplateLocaleUnavailable(string templateName, string locale) => Result.Invalid(
        detail: $"The {templateName} template is not available in locale '{locale}'.",
        field: "locale",
        message: $"The {templateName} template is not available in locale '{locale}'.");

    /// <summary>Returns a conflict when a template has no approved version to generate a draft from.</summary>
    public static Result TemplateNotApproved() => Result.Conflict(
        detail: "The document template has no approved version.");

    /// <summary>Returns the validation failure for a contract template version without approved legal text.</summary>
    /// <param name="templateName">The lowercase template name, such as <c>tour service contract</c>.</param>
    /// <param name="jurisdiction">The jurisdiction of the unapproved legal text, or <see langword="null"/> when there is none.</param>
    /// <param name="locale">The locale of the template version.</param>
    public static Result LegalTextNotApproved(string templateName, string? jurisdiction, string locale)
    {
        var message = jurisdiction is null
            ? $"No approved legal text exists for the {templateName} in locale '{locale}'."
            : $"No approved legal text exists for the {templateName} in jurisdiction '{jurisdiction}' and locale '{locale}'.";
        return Result.Invalid(detail: message, field: "legalText", message: message);
    }

    /// <summary>Returns the failure for a generated field that the template does not declare.</summary>
    /// <param name="fieldId">The undeclared field identifier.</param>
    public static Result FieldNotInTemplate(string fieldId) => Result.Invalid(
        detail: $"Document field '{fieldId}' is not declared by the template.",
        field: "fields",
        message: "Document fields must be declared by the template.");

    /// <summary>Returns a length-validation failure.</summary>
    public static Result ValueTooLong(string field, int maxLength) => Result.Invalid(
        detail: $"{field} cannot exceed {maxLength} characters.",
        field: field,
        message: $"{field} cannot exceed {maxLength} characters.");

    /// <summary>Returns an invalid-value failure.</summary>
    public static Result InvalidValue(string field) => Result.Invalid(
        detail: $"{field} has an invalid value.",
        field: field,
        message: $"{field} has an invalid value.");

    /// <summary>Returns an empty-value validation failure.</summary>
    public static Result ValueRequired(string field) => Result.Invalid(
        detail: $"{field} is required.",
        field: field,
        message: $"{field} is required.");
}
