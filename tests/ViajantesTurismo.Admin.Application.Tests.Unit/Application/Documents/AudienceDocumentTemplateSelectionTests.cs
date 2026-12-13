using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Testing.Fakes;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class AudienceDocumentTemplateSelectionTests
{
    [Fact]
    public async Task A_partner_briefing_in_a_locale_that_is_not_a_language_tag_is_rejected_before_any_source_is_read()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var store = new FakeDocumentStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new GeneratePartnerBriefingCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(unitOfWork),
            DocumentTemplates.Registry);
        var command = new GeneratePartnerBriefingCommand(booking.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")))
        {
            Locale = "not a locale"
        };

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.LocaleInvalid().ConvertError<Guid>());
        var rejection = command.TakeRejectionAudit().ShouldNotBeNull();
        rejection.ReasonCode.ShouldBe(DocumentAuditReasonCode.ValidationRejected);
        rejection.BookingId.ShouldBe(booking.Id);
        store.AddedLineages.ShouldBeEmpty();
        unitOfWork.SaveEntitiesCallCount.ShouldBe(0);
    }

    [Fact]
    public async Task A_partner_briefing_from_a_template_the_registry_does_not_hold_is_a_state_conflict()
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var store = new FakeDocumentStore();
        var handler = new GeneratePartnerBriefingCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(new FakeUnitOfWork()));
        var command = new GeneratePartnerBriefingCommand(
            booking.Id, "unregistered-template", "1", DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")))
        {
            Locale = "not a locale"
        };

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.ShouldBe(DocumentErrors.TemplateNotApproved().ConvertError<Guid>());
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
        store.AddedLineages.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_tour_presentation_is_generated_from_the_registry_the_handler_was_given()
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto(name: "Andes Explorer", includedServices: ["Guide"]);
        var store = new FakeDocumentStore();
        var handler = new GenerateTourPresentationCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour),
            store,
            DocumentBrandingTestData.From(DocumentDraftTestData.CreateBrandingSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create(new FakeUnitOfWork()),
            DocumentTemplates.Registry);
        var command = new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.IsSuccess.ShouldBeTrue();
        var lineage = store.AddedLineages.ShouldHaveSingleItem();
        lineage.Type.ShouldBe(DocumentType.TourPresentation);
        lineage.Revisions.ShouldHaveSingleItem().Id.ShouldBe(result.Value);
    }
}
