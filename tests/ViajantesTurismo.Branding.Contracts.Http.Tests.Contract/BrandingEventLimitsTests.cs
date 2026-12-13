using ViajantesTurismo.Branding.Contracts.IntegrationEvents.Branding;

namespace ViajantesTurismo.Branding.Contracts.Http.Tests.Contract;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.ContractCategory)]
public sealed class BrandingEventLimitsTests
{
    [Theory]
    [InlineData('a', BrandingEventLimits.MaxPayloadBytes)]
    [InlineData('\u00E9', BrandingEventLimits.MaxPayloadBytes / 2)]
    public void A_payload_fits_up_to_the_byte_budget_and_is_refused_one_character_over(char character, int charactersAtTheLimit)
    {
        // Arrange
        var atTheLimit = new string(character, charactersAtTheLimit);
        var overTheLimit = new string(character, charactersAtTheLimit + 1);
        Action ensureOverTheLimit = () => BrandingEventLimits.EnsurePayloadFits(overTheLimit);

        // Act
        BrandingEventLimits.EnsurePayloadFits(atTheLimit);
        var exception = ensureOverTheLimit.ShouldThrow<InvalidOperationException>();

        // Assert
        exception.Message.ShouldBe("The Branding event payload exceeds the configured byte limit.");
    }

    [Fact]
    public void A_missing_payload_is_refused()
    {
        // Arrange
        Action ensure = () => BrandingEventLimits.EnsurePayloadFits(null!);

        // Act
        var exception = ensure.ShouldThrow<ArgumentNullException>();

        // Assert
        exception.ParamName.ShouldBe("payload");
    }
}
