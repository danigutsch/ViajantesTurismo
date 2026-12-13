using SharedKernel.DocumentWorkflow;
using SharedKernel.Idempotency;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Api;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Domain.Tours;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Proves that one principal holding only the Admin role completes the partner and tour-presentation workflows.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class SingleAdminAudienceDocumentWorkflowTests
{
    [Fact]
    public async Task One_admin_principal_generates_reviews_approves_and_finalizes_a_partner_briefing_without_customer_names()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tourData = DocumentTourTestData.WithBooking(BookingStatus.Confirmed);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId));
        var store = new FakeDocumentStore();
        var soleAdmin = DocumentAuditTestData.CreateContext();
        var generate = new GeneratePartnerBriefingCommandHandler(
            sources,
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());

        // Act
        var generated = await generate.Handle(
            new GeneratePartnerBriefingCommand(booking.Id, soleAdmin, IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), ct);
        var artifact = await AudienceDocumentWorkflow.ReviewApproveAndFinalize(store, sources, generated.Value, soleAdmin, ct);

        // Assert
        AdminAuthorization.PermissionsByRole["Admin"].ShouldContain(AdminAuthorization.DocumentManage);
        var document = store.AddedDocuments.ShouldHaveSingleItem();
        document.Type.ShouldBe(DocumentType.PartnerBriefing);
        document.Audience.ShouldBe(DocumentAudience.Partner);
        document.BookingId.ShouldBe(booking.Id);
        document.Latest().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        artifact.ShouldNotContain(booking.CustomerName, StringComparison.Ordinal);
        artifact.ShouldNotContain(booking.CompanionName!, StringComparison.Ordinal);
        artifact.ShouldContain("Partner briefing", StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_admin_principal_generates_reviews_approves_and_finalizes_a_tour_presentation_without_a_booking()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        var tour = DtoBuilders.BuildTourDto(name: "Andes Explorer", includedServices: ["Guide"]);
        var sources = new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour);
        var store = new FakeDocumentStore();
        var soleAdmin = DocumentAuditTestData.CreateContext();
        var generate = new GenerateTourPresentationCommandHandler(
            sources,
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());

        // Act
        var generated = await generate.Handle(
            new GenerateTourPresentationCommand(tour.Id, soleAdmin, IdempotencyKey.From(Guid.CreateVersion7().ToString("N"))), ct);
        var artifact = await AudienceDocumentWorkflow.ReviewApproveAndFinalize(store, sources, generated.Value, soleAdmin, ct);

        // Assert
        var document = store.AddedDocuments.ShouldHaveSingleItem();
        document.Type.ShouldBe(DocumentType.TourPresentation);
        document.Audience.ShouldBe(DocumentAudience.Prospect);
        document.TourId.ShouldBe(tour.Id);
        document.BookingId.ShouldBeNull();
        document.Latest().Status.ShouldBe(DocumentLifecycleStatus.Finalized);
        artifact.ShouldContain("Andes Explorer", StringComparison.Ordinal);
        artifact.ShouldContain("Tour presentation", StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tour_presentation_for_a_missing_tour_is_rejected_with_a_tour_scoped_audit_and_no_draft()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();
        var store = new FakeDocumentStore();
        var handler = new GenerateTourPresentationCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), null),
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());
        var command = new GenerateTourPresentationCommand(tourId, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.NotFound);
        store.AddedDocuments.ShouldBeEmpty();
        store.SaveCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        audit.TourId.ShouldBe(tourId);
        audit.BookingId.ShouldBeNull();
    }

    [Theory]
    [InlineData("pt-BR")]
    [InlineData("es")]
    public async Task Audience_documents_in_an_unavailable_locale_return_validation_without_fallback(string locale)
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto();
        var store = new FakeDocumentStore();
        var handler = new GenerateTourPresentationCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour),
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());
        var command = new GenerateTourPresentationCommand(tour.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")))
        {
            Locale = locale,
        };

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull()["locale"].ShouldHaveSingleItem()
            .ShouldBe($"The tour presentation template is not available in locale '{locale}'.");
        store.AddedDocuments.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(BookingStatus.Pending)]
    [InlineData(BookingStatus.Cancelled)]
    public async Task A_partner_briefing_requires_an_accepted_booking(BookingStatus status)
    {
        // Arrange
        var tourData = DocumentTourTestData.WithBooking(status);
        var booking = ContractDraftRequiredSourceTestData.CompanionBooking(tourData);
        var store = new FakeDocumentStore();
        var handler = new GeneratePartnerBriefingCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.Found(booking), DtoBuilders.BuildTourDto(id: tourData.TourId)),
            tourData.TourStore,
            store,
            DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());
        var command = new GeneratePartnerBriefingCommand(booking.Id, DocumentAuditTestData.CreateContext(), IdempotencyKey.From(Guid.CreateVersion7().ToString("N")));

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        store.AddedDocuments.ShouldBeEmpty();
        command.TakeRejectionAudit().ShouldNotBeNull().ReasonCode.ShouldBe(DocumentAuditReasonCode.StateConflict);
    }
}
