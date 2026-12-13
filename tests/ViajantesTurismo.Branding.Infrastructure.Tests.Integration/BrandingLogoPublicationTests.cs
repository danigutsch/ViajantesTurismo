
namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
public sealed class BrandingLogoPublicationTests
{
    [Fact]
    public async Task A_save_without_a_logo_enqueues_an_event_with_no_logo_fields()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();

        // Act
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);

        // Assert
        var payload = scenario.ReadSnapshot().Outbox.ShouldHaveSingleItem().Payload.ShouldNotBeNull();
        payload.ShouldNotContain("LogoContent", StringComparison.Ordinal);
        payload.ShouldNotContain("LogoSha256", StringComparison.Ordinal);
        payload.ShouldNotContain("LogoContentType", StringComparison.Ordinal);
    }
}
