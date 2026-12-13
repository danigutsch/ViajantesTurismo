using ViajantesTurismo.Catalog.Domain.Media;
using ViajantesTurismo.Catalog.Domain.PublicContent;
using ViajantesTurismo.Catalog.Domain.Tours;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit.DomainRules;

/// <summary>Verifies that Catalog value objects compare by every value they carry.</summary>
public sealed class CatalogValueEqualityTests
{
    [Fact]
    public void Tour_presentations_with_the_same_sanitized_values_are_equal()
    {
        // Arrange
        var first = CatalogTourPresentation.Create("Andes", "andes", "Summary", "Description", "Itinerary", "Seo", "Seo text").Value;
        var same = CatalogTourPresentation.Create(" Andes ", "Andes", "Summary", "Description", "Itinerary", "Seo", "Seo text").Value;

        // Act
        var areEqual = first.Equals(same);

        // Assert
        areEqual.ShouldBeTrue();
        first.GetHashCode().ShouldBe(same.GetHashCode());
    }

    [Theory]
    [InlineData("Alps", "andes", "Summary", "Description", "Itinerary", "Seo", "Seo text")]
    [InlineData("Andes", "alps", "Summary", "Description", "Itinerary", "Seo", "Seo text")]
    [InlineData("Andes", "andes", "Other", "Description", "Itinerary", "Seo", "Seo text")]
    [InlineData("Andes", "andes", "Summary", "Other", "Itinerary", "Seo", "Seo text")]
    [InlineData("Andes", "andes", "Summary", "Description", "Other", "Seo", "Seo text")]
    [InlineData("Andes", "andes", "Summary", "Description", "Itinerary", "Other", "Seo text")]
    [InlineData("Andes", "andes", "Summary", "Description", "Itinerary", "Seo", "Other")]
    public void Tour_presentations_differ_when_any_value_differs(
        string title, string slug, string summary, string description, string itinerary, string seoTitle, string seoDescription)
    {
        // Arrange
        var baseline = CatalogTourPresentation.Create("Andes", "andes", "Summary", "Description", "Itinerary", "Seo", "Seo text").Value;
        var other = CatalogTourPresentation.Create(title, slug, summary, description, itinerary, seoTitle, seoDescription).Value;

        // Act
        var areEqual = baseline.Equals(other);

        // Assert
        areEqual.ShouldBeFalse();
    }

    [Fact]
    public void Accessibility_texts_with_the_same_values_are_equal()
    {
        // Arrange
        var pendingSince = new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero);
        var first = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.EnglishUnitedStates, "Riders", "Dawn", false, true, true, pendingSince).Value;
        var same = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.EnglishUnitedStates, " Riders ", "Dawn", false, true, true, pendingSince).Value;

        // Act
        var areEqual = first.Equals(same);

        // Assert
        areEqual.ShouldBeTrue();
        first.GetHashCode().ShouldBe(same.GetHashCode());
    }

    [Theory]
    [InlineData("Riders", "Dusk", true, false)]
    [InlineData("Walkers", "Dawn", true, false)]
    [InlineData("Riders", "Dawn", false, false)]
    [InlineData("Riders", "Dawn", true, true)]
    public void Accessibility_texts_differ_when_any_value_differs(string altText, string caption, bool requiresHumanReview, bool pending)
    {
        // Arrange
        DateTimeOffset? pendingSince = pending ? new DateTimeOffset(2026, 5, 4, 10, 0, 0, TimeSpan.Zero) : null;
        var baseline = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.EnglishUnitedStates, "Riders", "Dawn", false, true, false).Value;
        var other = PublicMediaImageAccessibilityText.Create(
            PublicContentCultures.EnglishUnitedStates, altText, caption, false, requiresHumanReview, false, pendingSince).Value;

        // Act
        var areEqual = baseline.Equals(other);

        // Assert
        areEqual.ShouldBeFalse();
    }

    [Fact]
    public void Accessibility_texts_in_different_languages_are_not_equal()
    {
        // Arrange
        var english = PublicMediaImageAccessibilityText.Create(PublicContentCultures.EnglishUnitedStates, "Riders", null, false, false, false).Value;
        var portuguese = PublicMediaImageAccessibilityText.Create(PublicContentCultures.PortugueseBrazil, "Riders", null, false, false, false).Value;

        // Act
        var areEqual = english.Equals(portuguese);

        // Assert
        areEqual.ShouldBeFalse();
    }
}
