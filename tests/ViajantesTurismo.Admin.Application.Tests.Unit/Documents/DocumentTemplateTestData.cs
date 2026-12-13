using SharedKernel.DocumentRendering;
using SharedKernel.DocumentWorkflow;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Builds template registry entries for template identity and version selection tests.</summary>
internal static class DocumentTemplateTestData
{
    /// <summary>The template identifier shared by the generated test entries.</summary>
    public const string TemplateId = "tour-service-contract";

    /// <summary>Creates one valid contract template entry at the given version and approval state.</summary>
    /// <remarks>The entry carries the built-in contract legal text so it can generate drafts.</remarks>
    public static DocumentTemplate Template(string version, DocumentTemplateApprovalState state) =>
        Template(version, state, DocumentTemplates.TourServiceContract.LegalText);

    /// <summary>Creates one valid contract template entry at the given version, approval state and legal text.</summary>
    public static DocumentTemplate Template(string version, DocumentTemplateApprovalState state, DocumentLegalText? legalText) => DocumentTemplate.Create(
        TemplateId,
        version,
        "tour service contract",
        DocumentType.BookingConfirmationContract,
        DocumentAudience.Customer,
        "en",
        "Tour service contract",
        "Contract details",
        DocumentTemplates.TourServiceContract.FieldOrder,
        state,
        legalText).Value;

    /// <summary>Creates a registry holding one contract template entry for each version and state.</summary>
    public static DocumentTemplateRegistry Registry(params (string Version, DocumentTemplateApprovalState State)[] versions) =>
        DocumentTemplateRegistry.Create([.. versions.Select(entry => Template(entry.Version, entry.State))]).Value;

    /// <summary>Gets a registry in which version 1 was retired and version 2 is the approved current version.</summary>
    public static DocumentTemplateRegistry BumpedRegistry => Registry(
        ("1", DocumentTemplateApprovalState.Retired),
        ("2", DocumentTemplateApprovalState.Approved));

    /// <summary>Creates a classified operational field with the given identifier.</summary>
    public static DocumentContentField Field(string fieldId) =>
        new(fieldId, fieldId, "value", DocumentPrivacyClassification.Operational, IsEditable: false);
}
