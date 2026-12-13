using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;
using SharedKernel.DocumentRendering;
using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Contracts.Application;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>
/// Covers the partner and tour-presentation audiences: each binds only its template's allowlisted fields from the
/// shared structured model, and the partner briefing never carries customer personal data.
/// </summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class AudienceDocumentDraftFactoryTests
{
    private const string PrimaryMarker = "SYNTHETIC_PRIMARY_TRAVELER_31C7";
    private const string CompanionMarker = "SYNTHETIC_COMPANION_TRAVELER_7B02";
    private const string NotesMarker = "SYNTHETIC_BOOKING_NOTE_19AF";

    [Fact]
    public void The_partner_briefing_binds_only_allowlisted_fields_without_customer_personal_data()
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(
            customerName: PrimaryMarker,
            companionId: Guid.CreateVersion7(),
            companionName: CompanionMarker,
            notes: NotesMarker,
            totalPrice: 4321.98m,
            principalBikeType: BikeTypeDto.EBike,
            companionBikeType: BikeTypeDto.Regular);
        var tour = DtoBuilders.BuildTourDto(name: "Andes", includedServices: ["Guide", "Breakfast"]);

        // Act
        var result = PartnerBriefingDraftFactory.Create(booking, tour, DocumentTemplates.TourPartnerBriefing, AudienceDocumentTestData.Branding());

        // Assert
        var fields = result.Value.Content.ReviewedFields();
        fields.Select(field => field.Id).ShouldBe(DocumentTemplates.TourPartnerBriefing.FieldOrder);
        fields.Select(field => field.Id).ShouldBe(PartnerBriefingDraftFactory.FieldAllowlist);
        fields.ShouldNotContain(field => field.PrivacyClassification == DocumentPrivacyClassification.PersonalData);
        fields.ShouldNotContain(field => field.PrivacyClassification == DocumentPrivacyClassification.SensitivePersonalData);
        foreach (var marker in new[] { PrimaryMarker, CompanionMarker, NotesMarker, "4321.98" })
        {
            fields.ShouldNotContain(field => field.Value.Contains(marker, StringComparison.Ordinal));
        }

        fields.ShouldHaveSingleItem(field => field.Id == "traveler-count").Value.ShouldBe("2");
        fields.ShouldHaveSingleItem(field => field.Id == "regular-bike-count").Value.ShouldBe("1");
        fields.ShouldHaveSingleItem(field => field.Id == "e-bike-count").Value.ShouldBe("1");
        fields.ShouldHaveSingleItem(field => field.Id == "included-services").Value.ShouldBe("Guide, Breakfast");
        fields.ShouldHaveSingleItem(field => field.Id == "partner-instructions").IsEditable.ShouldBeTrue();
        fields.Where(field => field.Id != "partner-instructions").ShouldNotContain(field => field.IsEditable);
        result.Value.Origin.TemplateId.ShouldBe(DocumentTemplates.TourPartnerBriefing.Id);
    }

    [Fact]
    public void The_partner_briefing_counts_a_booking_without_a_companion_as_one_traveler()
    {
        // Arrange
        var booking = DtoBuilders.BuildBookingDto(principalBikeType: BikeTypeDto.None);

        // Act
        var result = PartnerBriefingDraftFactory.Create(
            booking, DtoBuilders.BuildTourDto(), DocumentTemplates.TourPartnerBriefing, AudienceDocumentTestData.Branding());

        // Assert
        var fields = result.Value.Content.ReviewedFields();
        fields.ShouldHaveSingleItem(field => field.Id == "traveler-count").Value.ShouldBe("1");
        fields.ShouldHaveSingleItem(field => field.Id == "regular-bike-count").Value.ShouldBe("0");
        fields.ShouldHaveSingleItem(field => field.Id == "e-bike-count").Value.ShouldBe("0");
    }

    [Fact]
    public void The_tour_presentation_binds_itinerary_inclusions_pricing_and_a_call_to_action_from_the_tour()
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto(
            identifier: "ANDES-2027",
            name: "Andes",
            startDate: new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc),
            endDate: new DateTime(2027, 3, 8, 0, 0, 0, DateTimeKind.Utc),
            price: 2500m,
            singleRoomSupplementPrice: 300m,
            regularBikePrice: 120m,
            eBikePrice: 220m,
            currency: "EUR",
            includedServices: ["Guide", "Breakfast"]);

        // Act
        var result = TourPresentationDraftFactory.Create(tour, DocumentTemplates.TourPresentation, AudienceDocumentTestData.Branding());

        // Assert
        var content = result.Value;
        content.Origin.TemplateId.ShouldBe(DocumentTemplates.TourPresentation.Id);
        content.Content.ReviewedFields().Select(field => field.Id).ShouldBe(DocumentTemplates.TourPresentation.FieldOrder);
        content.Content.ReviewedFields().ShouldNotContain(field => field.PrivacyClassification != DocumentPrivacyClassification.Public);
        AudienceDocumentTestData.Value(content, "tour-reference").ShouldBe("ANDES-2027");
        AudienceDocumentTestData.Value(content, "tour-dates").ShouldBe("2027-03-01 to 2027-03-08");
        AudienceDocumentTestData.Value(content, "itinerary").ShouldBe("7 days from 2027-03-01 to 2027-03-08.");
        AudienceDocumentTestData.Value(content, "included-services").ShouldBe("Guide, Breakfast");
        AudienceDocumentTestData.Value(content, "price-double-occupancy").ShouldBe("EUR 2500.00");
        AudienceDocumentTestData.Value(content, "price-single-supplement").ShouldBe("EUR 300.00");
        AudienceDocumentTestData.Value(content, "price-regular-bike").ShouldBe("EUR 120.00");
        AudienceDocumentTestData.Value(content, "price-e-bike").ShouldBe("EUR 220.00");
        content.Content.ReviewedFields().Where(field => field.IsEditable).Select(field => field.Id).ShouldBe(["itinerary", "call-to-action"]);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("identifier")]
    public void A_tour_presentation_without_a_tour_name_or_reference_returns_a_validation_result(string missing)
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto();
        tour = missing == "name" ? tour with
        {
            Name = " "
        } : tour with
        {
            Identifier = string.Empty
        };

        // Act
        var result = TourPresentationDraftFactory.Create(tour, DocumentTemplates.TourPresentation, AudienceDocumentTestData.Branding());

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
        result.ErrorDetails.ShouldNotBeNull().ValidationErrors.ShouldNotBeNull().Keys
            .ShouldBe([missing == "name" ? "tour-name" : "tour-reference"]);
    }

    [Fact]
    public void The_tour_presentation_source_version_changes_with_pricing_and_inclusions()
    {
        // Arrange
        var tour = DtoBuilders.BuildTourDto();

        // Act
        var original = TourPresentationDraftFactory.CreateSourceVersion(tour);
        var repriced = TourPresentationDraftFactory.CreateSourceVersion(tour with
        {
            Price = tour.Price + 1
        });
        var reincluded = TourPresentationDraftFactory.CreateSourceVersion(tour with
        {
            IncludedServices = ["Dinner"]
        });

        // Assert
        repriced.ShouldNotBe(original);
        reincluded.ShouldNotBe(original);
    }

    [Fact]
    public void Every_audience_shares_the_canonical_structured_model_from_the_template_registry()
    {
        // Act
        var templates = new[] { DocumentTemplates.TourServiceContract, DocumentTemplates.TourPartnerBriefing, DocumentTemplates.TourPresentation };

        // Assert
        templates.Select(template => template.Audience).ShouldBe([DocumentAudience.Customer, DocumentAudience.Partner, DocumentAudience.Prospect]);
        templates.Select(template => template.DocumentType)
            .ShouldBe([DocumentType.BookingConfirmationContract, DocumentType.PartnerBriefing, DocumentType.TourPresentation]);
        templates.ShouldNotContain(template => template.Locale != "en" || !template.IsApproved);
        templates.ShouldNotContain(template => !DocumentTemplates.Registry.IsCurrent(template.Id, template.Version));
    }
}
