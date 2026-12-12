using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Covers regeneration of partner briefings and tour presentations from their own current templates.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class AudienceDocumentRegenerationTests
{
    [Fact]
    public async Task A_partner_briefing_regenerates_from_the_current_partner_template_without_customer_names()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId));
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var generated = await new GeneratePartnerBriefingCommandHandler(
                sources, tourData.TourStore, store, branding, TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GeneratePartnerBriefingCommand(booking.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, sources, tourData.TourStore, branding, TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));

        // Act
        var result = await handler.Handle(
            new RegenerateDocumentDraftCommand(generated.Value, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);

        // Assert
        var replacement = store.LastLoadedLineage.ShouldNotBeNull().GetRevision(result.Value).ShouldNotBeNull();
        replacement.Type.ShouldBe(DocumentType.PartnerBriefing);
        replacement.TemplateId.ShouldBe(DocumentTemplates.TourPartnerBriefing.Id);
        replacement.BookingId.ShouldBe(booking.Id);
        replacement.Fields.Select(field => field.FieldId).ShouldBe(PartnerBriefingDraftFactory.FieldAllowlist);
        replacement.Fields.ShouldNotContain(field => field.Value.Contains(booking.CustomerName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_tour_presentation_regenerates_from_the_current_tour_and_keeps_its_tour_scope()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto(name: "Andes");
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var generated = await new GenerateTourPresentationCommandHandler(
                new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour), store, branding, TimeProvider.System,
                DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var repriced = tour with
        {
            Price = tour.Price + 100
        };
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), repriced), new FakeTourStore(), branding,
            TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));

        // Act
        var result = await handler.Handle(
            new RegenerateDocumentDraftCommand(generated.Value, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);

        // Assert
        var replacement = store.LastLoadedLineage.ShouldNotBeNull().GetRevision(result.Value).ShouldNotBeNull();
        replacement.TourId.ShouldBe(tour.Id);
        replacement.BookingId.ShouldBeNull();
        replacement.TemplateId.ShouldBe(DocumentTemplates.TourPresentation.Id);
        replacement.ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.SourceChanged);
    }

    [Fact]
    public async Task A_tour_presentation_whose_tour_is_gone_is_not_regenerated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto();
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var generated = await new GenerateTourPresentationCommandHandler(
                new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour), store, branding, TimeProvider.System,
                DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), null), new FakeTourStore(), branding,
            TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));
        var command = new RegenerateDocumentDraftCommand(generated.Value, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        audit.TourId.ShouldBe(tour.Id);
        audit.BookingId.ShouldBeNull();
        store.LastLoadedLineage.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Regeneration_rejects_a_stale_version_of_the_document_s_own_template()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto();
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var generated = await new GenerateTourPresentationCommandHandler(sources, store, branding, TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store, sources, new FakeTourStore(), branding, TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork));
        var command = new RegenerateDocumentDraftCommand(
            generated.Value, DocumentTemplates.TourPresentation.Id, "0", DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }

    [Theory]
    [InlineData("branding", ResultStatus.Unavailable, DocumentAuditReasonCode.BrandingUnavailable)]
    [InlineData("blank-name", ResultStatus.Invalid, DocumentAuditReasonCode.ValidationRejected)]
    public async Task A_tour_presentation_regeneration_rejection_keeps_the_revision_and_audits_the_tour(
        string rejection, ResultStatus expectedStatus, DocumentAuditReasonCode expectedReason)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto();
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var generated = await new GenerateTourPresentationCommandHandler(
                new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour), store,
                DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()), TimeProvider.System,
                DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var current = rejection == "blank-name" ? tour with
        {
            Name = " "
        } : tour;
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), current),
            new FakeTourStore(),
            rejection == "branding"
                ? DocumentBrandingTestData.Projection(null)
                : DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));
        var command = new RegenerateDocumentDraftCommand(generated.Value, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(expectedStatus);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(expectedReason);
        audit.TourId.ShouldBe(tour.Id);
        store.LastLoadedLineage.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_partner_briefing_regeneration_with_an_invalid_tour_is_rejected_as_validation()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var branding = DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings());
        var generated = await new GeneratePartnerBriefingCommandHandler(
                new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour), tourData.TourStore, store, branding,
                TimeProvider.System, DocumentIdempotencyTestData.Create(unitOfWork))
            .Handle(new GeneratePartnerBriefingCommand(booking.Id, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key()), ct);
        var handler = new RegenerateDocumentDraftCommandHandler(
            store,
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour with
            {
                Name = string.Empty
            }),
            tourData.TourStore,
            branding,
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork));
        var command = new RegenerateDocumentDraftCommand(generated.Value, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await handler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        audit.BookingId.ShouldBe(booking.Id);
    }
}
