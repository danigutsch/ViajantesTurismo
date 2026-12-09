namespace ViajantesTurismo.Branding.Infrastructure.Tests.Integration;

[Trait(SharedKernel.Testing.TestTraitNames.CategoryName, SharedKernel.Testing.TestTraitValues.EndpointCategory)]
public sealed class EfBrandingSettingsStoreLogoTests
{
    [Fact]
    public async Task First_settings_that_name_a_logo_are_refused_because_no_logo_is_stored_yet()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        var dto = BrandingSettingsTestData.CreateDto();
        dto.LogoUri = BrandingLogoPath.For(new string('a', BrandingLogoPath.HashLength));
        var settings = BrandingSettings.Create(dto, BrandingDefaults.AllowedFonts).Value;

        // Act
        var save = () => scenario.CreateStore().SaveSettings(settings, ct);

        // Assert
        _ = await save.ShouldThrow<ArgumentException>();
        scenario.ReadSnapshot().Current.ShouldBeNull();
    }

    [Fact]
    public async Task A_logo_replacement_writes_nothing_when_the_precondition_is_false()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);

        // Act
        var replaced = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => false, ct);

        // Assert
        replaced.ShouldBeNull();
        var snapshot = scenario.ReadSnapshot();
        snapshot.Current.ShouldNotBeNull().LogoSha256.ShouldBeNull();
        snapshot.Revisions.ShouldHaveSingleItem();
        var storedLogo = await scenario.CreateStore().GetLogo(logo.Sha256, ct);
        storedLogo.ShouldBeNull();
    }

    [Fact]
    public async Task A_logo_cannot_be_attached_before_revisions_have_started()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);

        // Act
        var replace = () => scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);

        // Assert
        _ = await replace.ShouldThrow<InvalidOperationException>();
        var storedLogo = await scenario.CreateStore().GetLogo(logo.Sha256, ct);
        storedLogo.ShouldBeNull();
    }

    [Fact]
    public async Task Replacing_the_logo_with_the_same_logo_keeps_the_revision_and_publishes_nothing()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);
        var first = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);

        // Act
        var second = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);

        // Assert
        first.ShouldNotBeNull().SourceRevision.ShouldBe(2);
        second.ShouldNotBeNull().SourceRevision.ShouldBe(2);
        second.Settings.LogoUri.ShouldBe(BrandingLogoPath.For(logo.Sha256));
        var snapshot = scenario.ReadSnapshot();
        snapshot.Revisions.Count.ShouldBe(2);
        snapshot.Outbox.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Clearing_a_logo_that_was_never_set_keeps_the_revision()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);

        // Act
        var cleared = await scenario.CreateStore().ReplaceLogoIfMatch(null, _ => true, ct);

        // Assert
        cleared.ShouldNotBeNull().SourceRevision.ShouldBe(1);
        scenario.ReadSnapshot().Outbox.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Clearing_the_stored_logo_appends_a_revision_without_a_logo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);
        _ = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);

        // Act
        var cleared = await scenario.CreateStore().ReplaceLogoIfMatch(null, _ => true, ct);

        // Assert
        var snapshot = cleared.ShouldNotBeNull();
        snapshot.SourceRevision.ShouldBe(3);
        snapshot.Settings.LogoUri.ShouldBeNull();
        var current = scenario.ReadSnapshot().Current.ShouldNotBeNull();
        current.LogoSha256.ShouldBeNull();
        current.LogoUri.ShouldBeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(BrandingLogoLimits.MaxEncodedBytes + 1)]
    public async Task A_logo_outside_the_encoded_size_range_is_refused(int length)
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[length]);

        // Act
        var replace = () => scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);

        // Assert
        _ = await replace.ShouldThrow<ArgumentException>();
        var snapshot = scenario.ReadSnapshot();
        snapshot.Current.ShouldNotBeNull().LogoSha256.ShouldBeNull();
        snapshot.Revisions.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Settings_that_name_a_logo_other_than_the_stored_one_are_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);
        _ = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);
        var dto = BrandingSettingsTestData.CreateDto("Other logo");
        dto.LogoUri = BrandingLogoPath.For(new string('b', BrandingLogoPath.HashLength));
        var settings = BrandingSettings.Create(dto, BrandingDefaults.AllowedFonts).Value;

        // Act
        var save = () => scenario.CreateStore().SaveSettings(settings, ct);

        // Assert
        _ = await save.ShouldThrow<ArgumentException>();
        var current = scenario.ReadSnapshot().Current.ShouldNotBeNull();
        current.BrandName.ShouldBe("Viajantes");
        current.LogoSha256.ShouldBe(logo.Sha256);
    }

    [Fact]
    public async Task An_edit_that_keeps_a_logo_whose_bytes_are_missing_fails_instead_of_publishing_without_them()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();
        await scenario.CreateStore().SaveSettings(BrandingSettingsTestData.CreateSettings(), ct);
        var logo = BrandingLogo.FromEncodedBytes(BrandingLogoWireFormatData.LogoBytes);
        _ = await scenario.CreateStore().ReplaceLogoIfMatch(logo, _ => true, ct);
        await scenario.RemoveStoredLogos(ct);
        var dto = BrandingSettingsTestData.CreateDto("Renamed");
        dto.LogoUri = BrandingLogoPath.For(logo.Sha256);
        var settings = BrandingSettings.Create(dto, BrandingDefaults.AllowedFonts).Value;

        // Act
        var save = () => scenario.CreateStore().SaveSettings(settings, ct);

        // Assert
        _ = await save.ShouldThrow<InvalidOperationException>();
        var snapshot = scenario.ReadSnapshot();
        snapshot.Current.ShouldNotBeNull().BrandName.ShouldBe("Viajantes");
        snapshot.Outbox.Count.ShouldBe(2);
    }

    [Fact]
    public async Task An_unknown_content_address_has_no_logo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        using var scenario = BrandingStoreScenario.Create();

        // Act
        var logo = await scenario.CreateStore().GetLogo(new string('c', BrandingLogoPath.HashLength), ct);

        // Assert
        logo.ShouldBeNull();
    }
}
