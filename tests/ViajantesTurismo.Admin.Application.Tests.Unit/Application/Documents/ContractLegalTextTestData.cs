using SharedKernel.Idempotency;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Builds contract registries, drafts and handlers for the contract legal text tests.</summary>
internal static class ContractLegalTextTestData
{
    /// <summary>Creates a registry holding one approved contract template version with the given legal text.</summary>
    public static DocumentTemplateRegistry RegistryWith(DocumentLegalText? legalText) =>
        DocumentTemplateRegistry.Create([DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Approved, legalText)]).Value;

    /// <summary>
    /// Creates a registry in which contract version 1 with <paramref name="first"/> was retired and version 2 with
    /// <paramref name="second"/> is the approved current version.
    /// </summary>
    public static DocumentTemplateRegistry BumpedRegistry(DocumentLegalText first, DocumentLegalText second) =>
        DocumentTemplateRegistry.Create(
        [
            DocumentTemplateTestData.Template("1", DocumentTemplateApprovalState.Retired, first),
            DocumentTemplateTestData.Template("2", DocumentTemplateApprovalState.Approved, second),
        ]).Value;

    /// <summary>Creates English Brazilian legal text with one liability clause of the given text and version.</summary>
    public static DocumentLegalText LiabilityText(string version, string clauseText) => DocumentLegalTextTestData.Create(
        version: version,
        clauses: [DocumentLegalClause.Create("liability", "Liability", clauseText).Value]).Value;

    /// <summary>Creates an approved contract draft generated from the given template version, ready to finalize.</summary>
    public static DocumentDraft ApprovedDraft(DocumentTemplate template, DateTime now)
    {
        var draft = DocumentDraftBuilder.Create(
            Guid.CreateVersion7(),
            DocumentType.BookingConfirmationContract,
            DocumentAudience.Customer,
            template.Id,
            template.Version,
            "SOURCE-VERSION",
            [
                DocumentField.Create("booking-reference", "Booking reference", "ABC123", DocumentPrivacyClassification.Operational, false).Value,
                .. template.CreateLegalClauseFields().Value,
            ],
            "BRANDING-VERSION",
            "Viajantes Turismo",
            DocumentLogoTestData.DataUri,
            brandingSourceRevision: 1,
            now).Value;
        draft.BeginReview(now).IsSuccess.ShouldBeTrue();
        draft.Approve(now).IsSuccess.ShouldBeTrue();
        return draft;
    }

    /// <summary>Creates a finalize handler over a store holding the given draft and rendering from the given registry.</summary>
    public static FinalizeDocumentCommandHandler FinalizeHandler(DocumentDraft draft, DocumentTemplateRegistry templates)
    {
        var store = new FakeDocumentStore();
        store.Documents.Add(draft.Id, draft);
        return new FinalizeDocumentCommandHandler(new FakeDocumentDispositionHistoryStore(), store, new FakeUnitOfWork(), TimeProvider.System, new FakeDocumentSourceVersionReader(), templates);
    }

    /// <summary>Creates a generation command naming contract version 1 explicitly.</summary>
    public static GenerateContractDraftCommand VersionOneCommand(Guid bookingId) => new(
        bookingId,
        DocumentTemplates.TourServiceContractId,
        "1",
        DocumentAuditTestData.CreateContext(),
        IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

    /// <summary>Creates a generation handler that selects templates from the given registry.</summary>
    public static (GenerateContractDraftCommandHandler Handler, FakeDocumentStore Store, FakeUnitOfWork UnitOfWork) GenerateHandler(
        IDocumentSourceQuery sources, DocumentTourTestData tourData, DocumentTemplateRegistry templates)
    {
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GenerateContractDraftCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork),
            templates);
        return (handler, store, unitOfWork);
    }

    /// <summary>Creates the source query for an accepted companion booking on the test tour.</summary>
    public static ScriptedDocumentSourceQuery Sources(DocumentTourTestData tourData) => new(
        DocumentBookingSourceRead.Found(ContractDraftRequiredSourceTestData.CompanionBooking(tourData)),
        DtoBuilders.BuildTourDto(id: tourData.TourId));
}
