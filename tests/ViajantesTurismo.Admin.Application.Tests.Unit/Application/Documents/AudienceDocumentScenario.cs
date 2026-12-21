using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>
/// A partner briefing or tour presentation that was generated from the sources the scenario was created with, with the
/// regenerate handler over the sources and branding that are current now. A test replaces what changed since.
/// </summary>
internal sealed class AudienceDocumentScenario
{
    private AudienceDocumentScenario(Guid documentId, FakeDocumentStore store, IDocumentSourceQuery sources, ITourStore tourStore)
    {
        DocumentId = documentId;
        Store = store;
        Sources = sources;
        TourStore = tourStore;
    }

    /// <summary>Gets the generated document.</summary>
    public Guid DocumentId
    {
        get;
    }

    /// <summary>Gets the document store.</summary>
    public FakeDocumentStore Store
    {
        get;
    }

    /// <summary>Gets or sets the sources the regeneration reads, which start as the ones the document was generated from.</summary>
    public IDocumentSourceQuery Sources
    {
        get; set;
    }

    /// <summary>Gets the tour write store the regeneration reads.</summary>
    public ITourStore TourStore
    {
        get;
    }

    /// <summary>Gets or sets the branding source of the regeneration, which starts valid.</summary>
    public DocumentBrandingSource Branding
    {
        get; set;
    } = DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings());

    /// <summary>Gets the regenerate handler over the current sources and branding.</summary>
    public RegenerateDocumentDraftCommandHandler RegenerateHandler =>
        new(Store, Sources, TourStore, Branding, TimeProvider.System, DocumentIdempotencyTestData.Create());

    /// <summary>Creates the command that regenerates the document under its own template.</summary>
    public RegenerateDocumentDraftCommand RegenerateCommand() =>
        new(DocumentId, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

    /// <summary>Generates a partner briefing of the booking.</summary>
    public static async Task<AudienceDocumentScenario> PartnerBriefing(
        DocumentTourTestData tourData, GetBookingDto booking, GetTourDto tour, CancellationToken ct)
    {
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour);
        var store = new FakeDocumentStore();
        var generated = await new GeneratePartnerBriefingCommandHandler(
                sources,
                tourData.TourStore,
                store,
                DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
                TimeProvider.System,
                DocumentIdempotencyTestData.Create())
            .Handle(new GeneratePartnerBriefingCommand(booking.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        return new AudienceDocumentScenario(generated.Value, store, sources, tourData.TourStore);
    }

    /// <summary>Generates a tour presentation of the tour, which needs no booking.</summary>
    public static async Task<AudienceDocumentScenario> TourPresentation(GetTourDto tour, CancellationToken ct)
    {
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour);
        var store = new FakeDocumentStore();
        var generated = await new GenerateTourPresentationCommandHandler(
                sources,
                store,
                DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
                TimeProvider.System,
                DocumentIdempotencyTestData.Create())
            .Handle(new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        return new AudienceDocumentScenario(generated.Value, store, sources, new FakeTourStore());
    }
}
