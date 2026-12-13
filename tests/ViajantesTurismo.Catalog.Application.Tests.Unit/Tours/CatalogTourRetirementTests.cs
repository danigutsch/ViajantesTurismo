using SharedKernel.Results;
using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.Tours;

/// <summary>Verifies the identifiers a Catalog tour retirement requires and what a retired tour refuses.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class CatalogTourRetirementTests
{
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Retirement_requires_both_the_source_and_the_retirement_identifier(bool emptyAdminTourId, bool emptyRetirementId)
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        var adminTourId = emptyAdminTourId ? Guid.Empty : tour.AdminTourId;
        var retirementId = emptyRetirementId ? Guid.Empty : Guid.CreateVersion7();
        Action retire = () => tour.Retire(adminTourId, retirementId);

        // Act
        var exception = retire.ShouldThrow<ArgumentException>();

        // Assert
        exception.Message.ShouldBe("Tour retirement requires source and retirement identifiers.");
        tour.RetirementId.ShouldBeNull();
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Fact]
    public void Retirement_must_name_the_source_tour_of_the_catalog_tour()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ClearUncommittedEvents();
        Action retire = () => tour.Retire(Guid.CreateVersion7(), Guid.CreateVersion7());

        // Act
        var exception = retire.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("Retirement must match the Admin tour identifier.");
        tour.RetirementId.ShouldBeNull();
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_retired_tour_accepts_the_same_retirement_again_and_refuses_a_different_one()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        var retirementId = Guid.CreateVersion7();
        tour.Retire(tour.AdminTourId, retirementId);
        tour.ClearUncommittedEvents();
        Action different = () => tour.Retire(tour.AdminTourId, Guid.CreateVersion7());

        // Act
        tour.Retire(tour.AdminTourId, retirementId);
        var exception = different.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The Catalog tour already has a different retirement identifier.");
        tour.RetirementId.ShouldBe(retirementId);
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }

    [Fact]
    public void A_retired_tour_with_complete_public_content_cannot_be_published()
    {
        // Arrange
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), Guid.CreateVersion7(), "andes-2026", "Andes 2026", Guid.CreateVersion7());
        tour.ChangePresentation(tour.Title, tour.Slug, "Ride the Andes.", "", "", "", "").IsSuccess.ShouldBeTrue();
        tour.Retire(tour.AdminTourId, Guid.CreateVersion7());
        tour.ClearUncommittedEvents();

        // Act
        var published = tour.Publish();

        // Assert
        published.Status.ShouldBe(ResultStatus.Conflict);
        published.ErrorDetails.ShouldNotBeNull().Detail.ShouldBe("Retired tours cannot be edited or published.");
        tour.IsPublished.ShouldBeFalse();
        tour.GetUncommittedEvents().ShouldBeEmpty();
    }
}
