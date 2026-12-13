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

    /// <summary>Creates a document whose approved revision was generated from the given template version, ready to finalize.</summary>
    public static TravelDocument ApprovedDocument(DocumentTemplate template, DateTimeOffset now)
    {
        var content = template.CreateContent([TravelDocumentBuilder.Reference("ABC123")], TravelDocumentBuilder.Branding).Value;
        var document = TravelDocumentBuilder.Create(
            createdAt: now,
            draft: TravelDocumentBuilder.Draft(Guid.CreateVersion7(), template.Version, content: content));
        return document.Approved(document.Latest().Id, now);
    }

    /// <summary>Creates a finalize handler over a store holding the given document and rendering from the given registry.</summary>
    public static FinalizeDocumentCommandHandler FinalizeHandler(TravelDocument document, DocumentTemplateRegistry templates)
    {
        var store = new FakeDocumentStore();
        store.Add(document);
        return new FinalizeDocumentCommandHandler(
            new FakeDocumentDispositionHistoryStore(), store, TimeProvider.System, new FakeDocumentSourceVersionReader(), templates);
    }

    /// <summary>Creates a generation command naming contract version 1 explicitly.</summary>
    public static GenerateContractDraftCommand VersionOneCommand(Guid bookingId) => new(
        bookingId,
        DocumentTemplates.TourServiceContractId,
        "1",
        DocumentAuditTestData.CreateContext(),
        IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

    /// <summary>Creates a generation handler that selects templates from the given registry.</summary>
    public static (GenerateContractDraftCommandHandler Handler, FakeDocumentStore Store) GenerateHandler(
        IDocumentSourceQuery sources, DocumentTourTestData tourData, DocumentTemplateRegistry templates)
    {
        var store = new FakeDocumentStore();
        var handler = new GenerateContractDraftCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(),
            templates);
        return (handler, store);
    }

    /// <summary>Creates the source query for an accepted companion booking on the test tour.</summary>
    public static ScriptedDocumentSourceQuery Sources(DocumentTourTestData tourData) => new(
        DocumentBookingSourceRead.Found(ContractDraftRequiredSourceTestData.CompanionBooking(tourData)),
        DtoBuilders.BuildTourDto(id: tourData.TourId));
}
