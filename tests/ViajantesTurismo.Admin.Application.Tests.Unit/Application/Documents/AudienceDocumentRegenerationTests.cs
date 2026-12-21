using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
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
        var scenario = await AudienceDocumentScenario.PartnerBriefing(tourData, booking, DtoBuilders.BuildTourDto(id: tourData.TourId), ct);

        // Act
        var result = await scenario.RegenerateHandler.Handle(scenario.RegenerateCommand(), ct);

        // Assert
        var document = scenario.Store.LastLoadedDocument.ShouldNotBeNull();
        var replacement = document.Revision(result.Value);
        document.Type.ShouldBe(DocumentType.PartnerBriefing);
        replacement.Origin.TemplateId.ShouldBe(DocumentTemplates.TourPartnerBriefing.Id);
        document.BookingId.ShouldBe(booking.Id);
        replacement.Content.ReviewedFields().Select(field => field.Id).ShouldBe(PartnerBriefingDraftFactory.FieldAllowlist);
        replacement.Content.ReviewedFields().ShouldNotContain(field => field.Value.Contains(booking.CustomerName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_tour_presentation_regenerates_from_the_current_tour_and_keeps_its_tour_scope()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto(name: "Andes");
        var scenario = await AudienceDocumentScenario.TourPresentation(tour, ct);
        var repriced = tour with
        {
            Price = tour.Price + 100
        };
        scenario.Sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), repriced);

        // Act
        var result = await scenario.RegenerateHandler.Handle(scenario.RegenerateCommand(), ct);

        // Assert
        var document = scenario.Store.LastLoadedDocument.ShouldNotBeNull();
        document.TourId.ShouldBe(tour.Id);
        document.BookingId.ShouldBeNull();
        document.Revision(result.Value).Origin.TemplateId.ShouldBe(DocumentTemplates.TourPresentation.Id);
        document.GetFacts(result.Value).ShouldNotBeNull().ManualReviewReasons.ShouldBe(DocumentManualReviewReasons.SourceChanged);
    }

    [Fact]
    public async Task A_tour_presentation_whose_tour_is_gone_is_not_regenerated()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto();
        var scenario = await AudienceDocumentScenario.TourPresentation(tour, ct);
        scenario.Sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), null);
        var command = scenario.RegenerateCommand();

        // Act
        var result = await scenario.RegenerateHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        audit.TourId.ShouldBe(tour.Id);
        audit.BookingId.ShouldBeNull();
        scenario.Store.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Regeneration_rejects_a_stale_version_of_the_document_s_own_template()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var scenario = await AudienceDocumentScenario.TourPresentation(DtoBuilders.BuildTourDto(), ct);
        var command = new RegenerateDocumentDraftCommand(
            scenario.DocumentId, DocumentTemplates.TourPresentation.Id, "0", DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await scenario.RegenerateHandler.Handle(command, ct);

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
        var scenario = await AudienceDocumentScenario.TourPresentation(tour, ct);
        var current = rejection == "blank-name" ? tour with
        {
            Name = " "
        } : tour;
        scenario.Sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), current);
        if (rejection == "branding")
        {
            scenario.Branding = DocumentBrandingTestData.Projection(null);
        }

        var command = scenario.RegenerateCommand();

        // Act
        var result = await scenario.RegenerateHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(expectedStatus);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(expectedReason);
        audit.TourId.ShouldBe(tour.Id);
        scenario.Store.LastLoadedDocument.ShouldNotBeNull().Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_partner_briefing_regeneration_with_an_invalid_tour_is_rejected_as_validation()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var tour = DtoBuilders.BuildTourDto(id: tourData.TourId);
        var scenario = await AudienceDocumentScenario.PartnerBriefing(tourData, booking, tour, ct);
        scenario.Sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), tour with
        {
            Name = string.Empty
        });
        var command = scenario.RegenerateCommand();

        // Act
        var result = await scenario.RegenerateHandler.Handle(command, ct);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        audit.BookingId.ShouldBe(booking.Id);
    }
}
