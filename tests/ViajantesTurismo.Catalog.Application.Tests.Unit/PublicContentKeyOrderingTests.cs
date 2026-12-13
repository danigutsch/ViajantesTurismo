using SharedKernel.Testing;
using ViajantesTurismo.Catalog.Domain;
using ViajantesTurismo.Catalog.Domain.PublicContent;

namespace ViajantesTurismo.Catalog.Application.Tests.Unit;

/// <summary>Verifies the ordinal ordering of public-content keys and the limits of persisted keys.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Catalog)]
public sealed class PublicContentKeyOrderingTests
{
    [Fact]
    public void Keys_order_by_ordinal_text_and_a_present_key_sorts_after_a_missing_one()
    {
        // Arrange
        var earlier = PublicContentKey.RequireCanonical("HOME.A");
        var later = PublicContentKey.RequireCanonical("HOME.B");
        var sameAsEarlier = PublicContentKey.RequireCanonical("HOME.A");

        // Act
        var earlierToLater = earlier.CompareTo(later);
        var laterToEarlier = later.CompareTo(earlier);
        var toSame = earlier.CompareTo(sameAsEarlier);
        var toMissing = earlier.CompareTo(null);

        // Assert
        earlierToLater.ShouldBeLessThan(0);
        laterToEarlier.ShouldBeGreaterThan(0);
        toSame.ShouldBe(0);
        toMissing.ShouldBe(1);
    }

    [Fact]
    public void Comparison_operators_agree_with_the_ordinal_order()
    {
        // Arrange
        var earlier = PublicContentKey.RequireCanonical("HOME.A");
        var later = PublicContentKey.RequireCanonical("HOME.B");
        var sameAsEarlier = PublicContentKey.RequireCanonical("HOME.A");

        // Act
        bool[] strictlyBefore = [earlier < later, later < earlier, earlier < sameAsEarlier];
        bool[] atOrBefore = [earlier <= later, later <= earlier, earlier <= sameAsEarlier];
        bool[] strictlyAfter = [earlier > later, later > earlier, earlier > sameAsEarlier];
        bool[] atOrAfter = [earlier >= later, later >= earlier, earlier >= sameAsEarlier];

        // Assert
        strictlyBefore.ShouldBe([true, false, false]);
        atOrBefore.ShouldBe([true, false, true]);
        strictlyAfter.ShouldBe([false, true, false]);
        atOrAfter.ShouldBe([false, true, true]);
    }

    [Fact]
    public void A_missing_persisted_key_is_refused_as_not_canonical()
    {
        // Arrange
        Action materialize = () => PublicContentKey.RequireCanonical(null!);

        // Act
        var exception = materialize.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The persisted public content key must be canonical.");
    }

    [Fact]
    public void A_persisted_key_at_the_length_limit_is_accepted()
    {
        // Arrange
        var atLimit = new string('A', CatalogDomainLimits.MaxDefaultLength);

        // Act
        var key = PublicContentKey.RequireCanonical(atLimit);

        // Assert
        key.Value.ShouldBe(atLimit);
        key.ToString().ShouldBe(atLimit);
    }

    [Fact]
    public void The_supported_public_cultures_are_english_for_the_united_states_and_brazilian_portuguese()
    {
        // Act
        var english = PublicContentCultures.EnglishUnitedStates.ToString();
        var portuguese = PublicContentCultures.PortugueseBrazil.ToString();

        // Assert
        english.ShouldBe("en-US");
        portuguese.ShouldBe("pt-BR");
    }
}
