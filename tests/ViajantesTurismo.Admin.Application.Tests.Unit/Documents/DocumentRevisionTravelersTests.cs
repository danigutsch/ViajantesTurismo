using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;
using ViajantesTurismo.Admin.Testing;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Covers the travelers each document revision records when it is generated.</summary>
[Trait(TestTraitNames.CapabilityName, AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRevisionTravelersTests
{
    [Fact]
    public void The_first_revision_of_a_booking_document_records_the_travelers_it_was_generated_for()
    {
        // Arrange
        Guid[] travelers = [Guid.CreateVersion7(), Guid.CreateVersion7()];

        // Act
        var result = TravelDocumentTestData.CreateFor(travelers, DocumentType.BookingConfirmationContract);

        // Assert
        result.Value.Revisions.ShouldHaveSingleItem().TravelerCustomerIds.ShouldBe(travelers);
    }

    [Fact]
    public void A_revision_keeps_its_travelers_when_the_list_it_was_generated_from_changes_afterwards()
    {
        // Arrange
        var principal = Guid.CreateVersion7();
        var source = new List<Guid> { principal };
        var document = TravelDocumentTestData.CreateFor(source, DocumentType.BookingConfirmationContract).Value;

        // Act
        source.Add(Guid.CreateVersion7());

        // Assert
        document.Revisions.ShouldHaveSingleItem().TravelerCustomerIds.ShouldBe([principal]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_booking_document_needs_one_or_two_travelers(int count)
    {
        // Arrange
        Guid[] travelers = [.. Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7())];

        // Act
        var result = TravelDocumentTestData.CreateFor(travelers, DocumentType.BookingConfirmationContract);

        // Assert
        result.ShouldBeInvalid("travelerCustomerIds");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_booking_document_rejects_a_repeated_or_empty_traveler(bool repeated)
    {
        // Arrange
        var principal = Guid.CreateVersion7();

        // Act
        var result = TravelDocumentTestData.CreateFor([principal, repeated ? principal : Guid.Empty], DocumentType.BookingConfirmationContract);

        // Assert
        result.ShouldBeInvalid("travelerCustomerIds");
    }

    [Theory]
    [InlineData(DocumentType.BookingConfirmationContract, 1, true)]
    [InlineData(DocumentType.PartnerBriefing, 1, true)]
    [InlineData(DocumentType.PaymentInstructions, 1, true)]
    [InlineData(DocumentType.TourPresentation, 0, true)]
    [InlineData(DocumentType.TourPresentation, 1, false)]
    public void Only_a_booking_document_names_travelers(DocumentType type, int count, bool accepted)
    {
        // Arrange
        Guid[] travelers = [.. Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7())];

        // Act
        var result = TravelDocumentTestData.CreateFor(travelers, type);

        // Assert
        result.IsSuccess.ShouldBe(accepted);
    }
}
