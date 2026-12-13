using SharedKernel.DocumentWorkflow;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Covers each rejection of tour presentation generation: nothing is saved and the audit names the tour.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class TourPresentationGenerationRejectionTests
{
    [Theory]
    [InlineData("branding", ResultStatus.Unavailable, DocumentAuditReasonCode.BrandingUnavailable)]
    [InlineData("stale-version", ResultStatus.Conflict, DocumentAuditReasonCode.StateConflict)]
    [InlineData("booking-template", ResultStatus.Conflict, DocumentAuditReasonCode.StateConflict)]
    [InlineData("unknown-template", ResultStatus.Conflict, DocumentAuditReasonCode.StateConflict)]
    [InlineData("blank-name", ResultStatus.Invalid, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData("oversized-reference", ResultStatus.Invalid, DocumentAuditReasonCode.ValidationRejected)]
    [InlineData("empty-tour-id", ResultStatus.Invalid, DocumentAuditReasonCode.ValidationRejected)]
    public async Task A_rejected_presentation_saves_nothing_and_audits_the_tour(
        string rejection, ResultStatus expectedStatus, DocumentAuditReasonCode expectedReason)
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto(id: rejection == "empty-tour-id" ? Guid.Empty : Guid.CreateVersion7());
        tour = rejection switch
        {
            "blank-name" => tour with { Name = " " },
            "oversized-reference" => tour with { Identifier = new string('r', 129) },
            _ => tour,
        };
        var (templateId, templateVersion) = rejection switch
        {
            "stale-version" => (DocumentTemplates.TourPresentation.Id, "0"),
            "booking-template" => (DocumentTemplates.TourServiceContract.Id, DocumentTemplates.TourServiceContract.Version),
            "unknown-template" => ("unknown-template", "1"),
            _ => (DocumentTemplates.TourPresentation.Id, DocumentTemplates.TourPresentation.Version),
        };
        var store = new FakeDocumentStore();
        var handler = new GenerateTourPresentationCommandHandler(
            new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour),
            store,
            rejection == "branding"
                ? DocumentBrandingTestData.Projection(null)
                : DocumentBrandingTestData.From(DocumentBrandingTestData.CreateSettings()),
            TimeProvider.System,
            DocumentIdempotencyTestData.Create());
        var command = new GenerateTourPresentationCommand(
            tour.Id, templateId, templateVersion, DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Act
        var result = await handler.Handle(command, TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(expectedStatus);
        store.AddedDocuments.ShouldBeEmpty();
        store.SaveCount.ShouldBe(0);
        var audit = command.TakeRejectionAudit().ShouldNotBeNull();
        audit.ReasonCode.ShouldBe(expectedReason);
        audit.TourId.ShouldBe(tour.Id);
        audit.BookingId.ShouldBeNull();
    }

    [Theory]
    [InlineData(" ", "tour-name")]
    [InlineData("oversized", "tour-name")]
    public void A_partner_briefing_without_a_usable_tour_name_returns_a_validation_result(string name, string expectedField)
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto() with
        {
            Name = name == "oversized" ? new string('n', 129) : name
        };

        // Act
        var result = PartnerBriefingDraftFactory.Create(
            DtoBuilders.BuildBookingDto(), tour, DocumentTemplates.TourPartnerBriefing, AudienceDocumentTestData.Branding());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys.ShouldBe([expectedField]);
    }

    [Fact]
    public void A_template_that_does_not_declare_a_bound_field_rejects_the_audience_content()
    {
        // Act
        var result = PartnerBriefingDraftFactory.Create(
            DtoBuilders.BuildBookingDto(), DtoBuilders.BuildTourDto(), DocumentTemplates.TourPresentation, AudienceDocumentTestData.Branding());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().Detail.ShouldNotBeNull().ShouldContain("is not declared by the template", StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_tour_source_version_reader_reports_a_missing_tour_and_reads_a_present_one()
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto();
        var reader = new DocumentSourceVersionReader(new ScriptedDocumentSourceQuery(DocumentBookingSourceRead.MissingBooking(), tour));

        // Act
        var missing = await reader.ReadTour(Guid.CreateVersion7(), TestContext.Current.CancellationToken);
        var present = await reader.ReadTour(tour.Id, TestContext.Current.CancellationToken);

        // Assert
        missing.Result.Status.ShouldBe(ResultStatus.NotFound);
        missing.MissingSource.ShouldBe(DocumentSourceKind.Tour);
        missing.AuditReasonCode.ShouldBe(DocumentAuditReasonCode.TourNotFound);
        present.Result.Value.ShouldBe(TourPresentationDraftFactory.CreateSourceVersion(tour));
    }

    [Fact]
    public async Task Approving_a_revision_whose_template_version_is_not_registered_is_rejected()
    {
        // Arrange
        var document = TravelDocumentBuilder.Create(createdAt: TimeProvider.System.GetUtcNow(), templateVersion: "99");
        var store = new FakeDocumentStore();
        store.Add(document);
        var handler = new ApproveDocumentCommandHandler(store, TimeProvider.System, new FakeDocumentSourceVersionReader());
        document.BeginReview(document.Latest().Id, TimeProvider.System.GetUtcNow()).IsSuccess.ShouldBeTrue();

        // Act
        var result = await handler.Handle(
            new ApproveDocumentCommand(document.Latest().Id, DocumentAuditTestData.CreateContext()), TestContext.Current.CancellationToken);

        // Assert
        result.Status.ShouldBe(ResultStatus.Conflict);
        document.Latest().Status.ShouldBe(DocumentLifecycleStatus.InReview);
    }

    [Fact]
    public void Partner_and_presentation_commands_audit_as_generation()
    {
        // Act
        var partner = new GeneratePartnerBriefingCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());
        var presentation = new GenerateTourPresentationCommand(Guid.CreateVersion7(), DocumentAuditTestData.CreateContext(), AudienceDocumentTestData.Key());

        // Assert
        partner.AuditOperation.ShouldBe(DocumentAuditOperation.Generate);
        presentation.AuditOperation.ShouldBe(DocumentAuditOperation.Generate);
        partner.Scope.Value.ShouldBe($"admin.documents.generate-partner-briefing:{partner.BookingId:N}");
        presentation.Scope.Value.ShouldBe($"admin.documents.generate-tour-presentation:{presentation.TourId:N}");
    }
}
