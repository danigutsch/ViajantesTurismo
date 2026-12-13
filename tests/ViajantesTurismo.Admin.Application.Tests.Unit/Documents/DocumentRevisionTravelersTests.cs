using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Admin.Domain.Documents;

namespace ViajantesTurismo.Admin.Application.Tests.Unit.Documents;

/// <summary>Covers the travelers each document revision records when it is generated.</summary>
[Trait(TestTraitNames.CapabilityName, Testing.AdminTestTraitValues.GeneratedDocumentsCapability)]
public sealed class DocumentRevisionTravelersTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void The_first_revision_of_a_booking_document_records_the_travelers_it_was_generated_for()
    {
        // Arrange
        Guid[] travelers = [Guid.CreateVersion7(), Guid.CreateVersion7()];

        // Act
        var result = DocumentLineageTestData.CreateForTravelers(travelers);

        // Assert
        result.Value.Revisions.ShouldHaveSingleItem().TravelerCustomerIds.ShouldBe(travelers);
    }

    [Fact]
    public void A_replacement_revision_records_its_own_travelers_and_leaves_the_replaced_revision_unchanged()
    {
        // Arrange
        var principal = Guid.CreateVersion7();
        var companion = Guid.CreateVersion7();
        var lineage = DocumentLineageTestData.CreateForTravelers([principal, companion]).Value;
        var first = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var replacement = lineage.CreateRevision(first.Id, DocumentLineageTestData.CreateContentFor([principal], "2"), Now, DocumentAuditTestData.CreateContext());

        // Assert
        replacement.Value.TravelerCustomerIds.ShouldBe([principal]);
        first.TravelerCustomerIds.ShouldBe([principal, companion]);
    }

    [Fact]
    public void A_revision_keeps_its_travelers_when_the_list_it_was_generated_from_changes_afterwards()
    {
        // Arrange
        var principal = Guid.CreateVersion7();
        var source = new List<Guid> { principal };
        var lineage = DocumentLineageTestData.CreateForTravelers(source).Value;

        // Act
        source.Add(Guid.CreateVersion7());

        // Assert
        lineage.Revisions.ShouldHaveSingleItem().TravelerCustomerIds.ShouldBe([principal]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void A_booking_document_needs_one_or_two_travelers(int count)
    {
        // Arrange
        Guid[] travelers = [.. Enumerable.Range(0, count).Select(_ => Guid.CreateVersion7())];

        // Act
        var result = DocumentLineageTestData.CreateForTravelers(travelers);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_booking_document_rejects_a_repeated_or_empty_traveler(bool repeated)
    {
        // Arrange
        var principal = Guid.CreateVersion7();

        // Act
        var result = DocumentLineageTestData.CreateForTravelers([principal, repeated ? principal : Guid.Empty]);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_booking_document_rejects_a_missing_traveler_list()
    {
        // Act
        var result = DocumentLineageTestData.CreateForTravelers(null!);

        // Assert
        result.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public void A_replacement_revision_of_a_booking_document_needs_a_traveler()
    {
        // Arrange
        var lineage = DocumentLineageTestData.CreateForTravelers([Guid.CreateVersion7()]).Value;
        var first = lineage.Revisions.ShouldHaveSingleItem();

        // Act
        var replacement = lineage.CreateRevision(first.Id, DocumentLineageTestData.CreateContentFor([], "2"), Now, DocumentAuditTestData.CreateContext());

        // Assert
        replacement.Status.ShouldBe(ResultStatus.Invalid);
        lineage.Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public void A_tour_document_records_no_traveler_and_rejects_one()
    {
        // Arrange
        var tourId = Guid.CreateVersion7();

        // Act
        var created = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            tourId, DocumentType.TourPresentation, DocumentAudience.Prospect, DocumentLineageTestData.CreateTourContent(), Now,
            DocumentAuditTestData.CreateContext());
        var rejected = DocumentLineage.CreateForTour(
            Guid.CreateVersion7(),
            tourId, DocumentType.TourPresentation, DocumentAudience.Prospect, DocumentLineageTestData.CreateContent(), Now,
            DocumentAuditTestData.CreateContext());

        // Assert
        created.Value.Revisions.ShouldHaveSingleItem().TravelerCustomerIds.ShouldBeEmpty();
        rejected.Status.ShouldBe(ResultStatus.Invalid);
    }
}
