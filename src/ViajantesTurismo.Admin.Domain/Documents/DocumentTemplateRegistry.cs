using SharedKernel.Results;

namespace ViajantesTurismo.Admin.Domain.Documents;

/// <summary>
/// Holds every registered version of every document template. New drafts use the highest approved version of a
/// template; drafts keep the version they were generated from, and approval and finalization require it to be current.
/// </summary>
public sealed class DocumentTemplateRegistry
{
    private readonly DocumentTemplate[] _templates;

    private DocumentTemplateRegistry(DocumentTemplate[] templates) => _templates = templates;

    /// <summary>Gets every registered template version.</summary>
    public IReadOnlyList<DocumentTemplate> Templates => _templates.AsReadOnly();

    /// <summary>Creates a registry, rejecting two entries with the same template identifier and version.</summary>
    /// <param name="templates">The registered template versions.</param>
    public static Result<DocumentTemplateRegistry> Create(IEnumerable<DocumentTemplate> templates)
    {
        ArgumentNullException.ThrowIfNull(templates);

        DocumentTemplate[] entries = [.. templates];
        var duplicate = entries
            .GroupBy(template => (template.Id, template.Version))
            .FirstOrDefault(group => group.Skip(1).Any());
        return duplicate is null
            ? Result.Ok(new DocumentTemplateRegistry(entries))
            : DocumentErrors.InvalidValue("templateVersion").ConvertError<DocumentTemplateRegistry>();
    }

    /// <summary>Finds one registered version regardless of its approval state.</summary>
    /// <param name="templateId">The template identifier.</param>
    /// <param name="templateVersion">The template version.</param>
    /// <returns>The registered version, or <see langword="null"/> when it is not registered.</returns>
    public DocumentTemplate? Find(string templateId, string templateVersion) =>
        _templates.FirstOrDefault(template =>
            string.Equals(template.Id, templateId, StringComparison.Ordinal) &&
            string.Equals(template.Version, templateVersion, StringComparison.Ordinal));

    /// <summary>Selects the highest approved version of a template, which new drafts are generated from.</summary>
    /// <param name="templateId">The template identifier.</param>
    /// <returns>The current version, or a conflict when the template has no approved version.</returns>
    public Result<DocumentTemplate> SelectCurrent(string templateId)
    {
        var current = _templates
            .Where(template => template.IsApproved && string.Equals(template.Id, templateId, StringComparison.Ordinal))
            .MaxBy(template => template.VersionNumber);
        return current is null
            ? DocumentErrors.TemplateNotApproved().ConvertError<DocumentTemplate>()
            : Result.Ok(current);
    }

    /// <summary>Selects the highest approved version of the template that produces a document type.</summary>
    /// <param name="documentType">The document type.</param>
    /// <returns>The current version, or a conflict when no approved template produces the type.</returns>
    public Result<DocumentTemplate> SelectCurrent(DocumentType documentType)
    {
        var current = _templates
            .Where(template => template.IsApproved && template.DocumentType == documentType)
            .MaxBy(template => template.VersionNumber);
        return current is null
            ? DocumentErrors.TemplateNotApproved().ConvertError<DocumentTemplate>()
            : Result.Ok(current);
    }

    /// <summary>Checks that a template version is the current, highest approved version of its template.</summary>
    /// <param name="templateId">The template identifier.</param>
    /// <param name="templateVersion">The template version to check.</param>
    /// <returns><see langword="true"/> when the version is current.</returns>
    public bool IsCurrent(string templateId, string templateVersion)
    {
        var current = SelectCurrent(templateId);
        return current.IsSuccess && string.Equals(current.Value.Version, templateVersion, StringComparison.Ordinal);
    }
}
