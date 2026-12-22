using SharedKernel.Branding;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Application.Tests.Unit.Api;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>
/// The booking, tour, branding and idempotency sources a contract draft is generated from, with the generate and
/// regenerate handlers over them. A test replaces the source that makes its case differ.
/// </summary>
internal sealed class DocumentSourceScenario
{
    private DocumentSourceScenario(FakeTourStore tourStore, Guid tourId, Guid bookingId)
    {
        TourStore = tourStore;
        TourId = tourId;
        BookingId = bookingId;
    }

    /// <summary>Gets the booking identifier.</summary>
    public Guid BookingId
    {
        get;
    }

    /// <summary>Gets the tour identifier.</summary>
    public Guid TourId
    {
        get;
    }

    /// <summary>Gets or sets the tour write store.</summary>
    public FakeTourStore TourStore
    {
        get; set;
    }

    /// <summary>Gets or sets the booking read model, or <see langword="null" /> when it is missing.</summary>
    public GetBookingDto? Booking
    {
        get; set;
    }

    /// <summary>Gets or sets the tour read model, or <see langword="null" /> when it is missing.</summary>
    public GetTourDto? Tour
    {
        get; set;
    }

    /// <summary>Gets or sets the branding source.</summary>
    public required DocumentBrandingSource Branding
    {
        get; set;
    }

    /// <summary>Gets or sets the command idempotency, which starts every operation by default.</summary>
    public DocumentCommandIdempotency Idempotency
    {
        get; set;
    } = DocumentIdempotencyTestData.Create();

    /// <summary>Gets the document store.</summary>
    public FakeDocumentStore Store
    {
        get;
    } = new();

    /// <summary>Gets the generate handler over the current sources.</summary>
    public GenerateContractDraftCommandHandler GenerateHandler =>
        new(new FakeQueryService(Booking, Tour), TourStore, Store, Branding, TimeProvider.System, Idempotency);

    /// <summary>Gets the regenerate handler over the current sources and the bumped template registry.</summary>
    public RegenerateDocumentDraftCommandHandler RegenerateHandler =>
        new(Store, new FakeQueryService(Booking, Tour), TourStore, Branding, TimeProvider.System, Idempotency,
            templates: DocumentTemplateTestData.BumpedRegistry);

    /// <summary>Creates the command that generates the contract draft of the booking from template version 1, under a new idempotency key.</summary>
    public GenerateContractDraftCommand GenerateCommand() => new(
        BookingId, DocumentTemplates.TourServiceContractId, "1", DocumentAuditTestData.CreateContext(), DocumentIdempotencyTestData.NewKey());

    /// <summary>Gets the review start handler over the document store.</summary>
    public BeginDocumentReviewCommandHandler BeginReviewHandler => new(Store, TimeProvider.System);

    /// <summary>Gets the field update handler over the document store.</summary>
    public UpdateDocumentFieldCommandHandler UpdateFieldHandler => new(Store, TimeProvider.System);

    /// <summary>Gets the approval handler, which compares the drafted source versions with the current sources.</summary>
    public ApproveDocumentCommandHandler ApproveHandler =>
        new(Store, TimeProvider.System, new DocumentSourceVersionReader(new FakeQueryService(Booking, Tour)));

    /// <summary>Creates a booking of the given status on a tour, a confirmed booking read model and valid branding.</summary>
    public static DocumentSourceScenario WithBooking(BookingStatus status = BookingStatus.Confirmed)
    {
        var data = DocumentTourTestData.WithBooking(status);
        return new DocumentSourceScenario(data.TourStore, data.TourId, data.BookingId)
        {
            Booking = DtoBuilders.BuildBookingDto(id: data.BookingId, tourId: data.TourId, status: BookingStatusDto.Confirmed),
            Tour = DtoBuilders.BuildTourDto(id: data.TourId),
            Branding = DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
        };
    }

    /// <summary>Creates sources that hold no booking, no tour and no branding settings.</summary>
    public static DocumentSourceScenario Empty() => new(new FakeTourStore(), Guid.CreateVersion7(), Guid.CreateVersion7())
    {
        Branding = DocumentBrandingTestData.From(new BrandingSettingsDto()),
    };

    /// <summary>Stores a generated draft document of the booking.</summary>
    public TravelDocument AddDraftDocument()
    {
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), bookingId: BookingId);
        Store.Add(document);
        return document;
    }
}
