using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Verifies the invariants of tour slugs, gallery change events and retirement.</summary>
public sealed class CatalogTourInvariantTests
{
    [Theory]
    [InlineData(true, null)]
    [InlineData(false, 1L)]
    [InlineData(true, 0L)]
    [InlineData(true, -1L)]
    public void Gallery_change_requires_a_placement_identity_together_with_a_positive_sequence(bool hasIntentId, long? sequence)
    {
        // Arrange
        var photoId = Guid.CreateVersion7();
        Guid? intentId = hasIntentId ? Guid.CreateVersion7() : null;

        // Act
        var create = () => new CatalogTourGalleryChanged(Guid.CreateVersion7(), [photoId], photoId, intentId, sequence);

        // Assert
        create.ShouldThrow<ArgumentException>().ParamName.ShouldBe("intentId");
    }

    [Fact]
    public void Gallery_change_rejects_the_empty_placement_identity()
    {
        // Arrange
        var photoId = Guid.CreateVersion7();

        // Act
        var create = () => new CatalogTourGalleryChanged(Guid.CreateVersion7(), [photoId], photoId, Guid.Empty, 1);

        // Assert
        create.ShouldThrow<ArgumentException>().ParamName.ShouldBe("intentId");
    }

    [Fact]
    public void Initial_slug_falls_back_to_the_tour_identifier_when_the_source_cannot_form_a_slug()
    {
        // Arrange
        var tourId = Guid.Parse("018f3f4e-7b1a-7c3d-9e2f-4a5b6c7d8e9f");

        // Act
        var slug = CatalogTourSlug.CreateInitial("東京", tourId);

        // Assert
        slug.ShouldBe("tour-018f3f4e7b1a7c3d9e2f4a5b6c7d8e9f");
    }

    [Theory]
    [InlineData("Not Canonical")]
    [InlineData(null)]
    public void Persisted_slug_must_be_canonical(string? slug)
    {
        // Act
        var require = () => CatalogTourSlug.RequireCanonical(slug);

        // Assert
        require.ShouldThrow<InvalidOperationException>().Message.ShouldBe("The persisted Catalog tour slug must be canonical.");
        CatalogTourSlug.RequireCanonical("andes-2026").ShouldBe("andes-2026");
    }

    [Fact]
    public void Retired_tour_rejects_a_different_retirement_but_accepts_the_same_one_again()
    {
        // Arrange
        var adminTourId = Guid.CreateVersion7();
        var retirementId = Guid.CreateVersion7();
        var tour = CatalogTour.CreateDraft(Guid.CreateVersion7(), adminTourId, "andes", "Andes", Guid.CreateVersion7());
        tour.Retire(adminTourId, retirementId);
        var eventsAfterRetirement = tour.GetUncommittedEvents().Count;

        // Act
        var retireAgain = () => tour.Retire(adminTourId, Guid.CreateVersion7());
        tour.Retire(adminTourId, retirementId);

        // Assert
        retireAgain.ShouldThrow<InvalidOperationException>().Message
            .ShouldBe("The Catalog tour already has a different retirement identifier.");
        tour.GetUncommittedEvents().Count.ShouldBe(eventsAfterRetirement);
        tour.RetirementId.ShouldBe(retirementId);
    }
}
