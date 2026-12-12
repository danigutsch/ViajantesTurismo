using SharedKernel.Testing;
using ViajantesTurismo.Admin.Application.Documents;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing.Builders;
using ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Application.Documents;

/// <summary>Covers the travelers each document factory hands to the revision it generates.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class BookingDocumentTravelerRecordingTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_contract_draft_names_the_principal_traveler_and_the_companion_of_its_booking(bool hasCompanion)
    {
        // Arrange
        var principalId = Guid.CreateVersion7();
        Guid? companionId = hasCompanion ? Guid.CreateVersion7() : null;
        var booking = DtoBuilders.BuildBookingDto(
            customerId: principalId, companionId: companionId, companionName: hasCompanion ? "Synthetic Companion" : null);

        // Act
        var result = ContractDraftSourceTestData.CreateDraft(booking, DtoBuilders.BuildTourDto());

        // Assert
        result.Value.TravelerCustomerIds.ShouldBe(hasCompanion ? [principalId, companionId!.Value] : [principalId]);
    }

    [Fact]
    public void A_partner_briefing_names_the_travelers_of_its_booking_although_its_fields_name_nobody()
    {
        // Arrange
        var principalId = Guid.CreateVersion7();
        var companionId = Guid.CreateVersion7();
        var booking = DtoBuilders.BuildBookingDto(customerId: principalId, companionId: companionId, companionName: "Synthetic Companion");

        // Act
        var result = PartnerBriefingDraftFactory.Create(
            booking, DtoBuilders.BuildTourDto(), DocumentTemplates.TourPartnerBriefing, AudienceDocumentTestData.Branding());

        // Assert
        result.Value.TravelerCustomerIds.ShouldBe([principalId, companionId]);
    }

    [Fact]
    public void A_tour_presentation_names_no_traveler()
    {
        // Act
        var result = TourPresentationDraftFactory.Create(
            DtoBuilders.BuildTourDto(), DocumentTemplates.TourPresentation, AudienceDocumentTestData.Branding());

        // Assert
        result.Value.TravelerCustomerIds.ShouldBeEmpty();
    }
}
