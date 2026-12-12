using System.Text;
using System.Text.Json;
using SharedKernel.Branding;
using SharedKernel.Testing;
using ViajantesTurismo.Branding.Infrastructure;
using ViajantesTurismo.AppHost.Tests.Catalog.Infrastructure.Branding;

namespace ViajantesTurismo.AppHost.Tests.Branding.Infrastructure;

/// <summary>Verifies the revisions and the events of a stored logo.</summary>
[Trait(TestTraitNames.AreaName, TestAreas.Branding)]
[TestScope(TestScope.Integration)]
public sealed class BrandingLogoRevisionPostgreSqlTests(BrandingPostgreSqlMigrationScenario scenario)
    : IClassFixture<BrandingPostgreSqlMigrationScenario>
{
    [Fact]
    public async Task The_same_logo_again_changes_nothing_and_clearing_it_adds_a_revision_without_a_logo()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Store.Bootstrap(ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 1, 2, 3 });

        // Act
        var first = await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        var second = await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        var countsBeforeClear = await scenario.ReadRevisionCounts(ct);
        var cleared = await store.Store.ReplaceLogoIfMatch(null, _ => true, ct);
        await using var reader = scenario.CreateStore();
        var stored = await reader.Store.GetCurrent(ct);

        // Assert
        first.ShouldNotBeNull().SourceRevision.ShouldBe(2);
        second.ShouldNotBeNull().SourceRevision.ShouldBe(2);
        second.Settings.LogoUri.ShouldBe(BrandingLogoPath.For(logo.Sha256));
        countsBeforeClear.ShouldBe((2L, 2L, 2L));
        cleared.ShouldNotBeNull().SourceRevision.ShouldBe(3);
        stored.ShouldNotBeNull().SourceRevision.ShouldBe(3);
        stored.Settings.LogoUri.ShouldBeNull();
    }

    [Fact]
    public async Task Settings_that_name_a_logo_other_than_the_stored_one_are_refused()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Store.SaveSettings(BrandingPostgreSqlTestData.CreateSettings("Viajantes"), ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[] { 1, 2, 3 });
        await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        var other = BrandingPostgreSqlTestData.CreateSettings("Other logo", BrandingLogoPath.For(new string('b', BrandingLogoPath.HashLength)));

        // Act
        var save = () => store.Store.SaveSettings(other, ct);

        // Assert
        _ = await save.ShouldThrow<ArgumentException>();
        await using var reader = scenario.CreateStore();
        var stored = await reader.Store.GetCurrent(ct);
        stored.ShouldNotBeNull().Settings.BrandName.ShouldBe("Viajantes");
        stored.Settings.LogoUri.ShouldBe(BrandingLogoPath.For(logo.Sha256));
    }

    [Fact]
    public async Task Every_revision_with_a_logo_publishes_the_whole_logo_within_the_event_budget()
    {
        // Arrange
        var ct = TestContext.Current.CancellationToken;
        await scenario.ResetSchemas(ct);
        await scenario.ApplyMigrations(ct);
        await using var store = scenario.CreateStore();
        await store.Store.SaveSettings(BrandingPostgreSqlTestData.CreateSettings("Viajantes"), ct);
        var logo = BrandingLogo.FromEncodedBytes(new byte[BrandingLogoLimits.MaxEncodedBytes]);
        var renamed = BrandingPostgreSqlTestData.CreateSettings(
            new string('é', BrandingContractConstants.MaxBrandNameLength), BrandingLogoPath.For(logo.Sha256));

        // Act
        await store.Store.ReplaceLogoIfMatch(logo, _ => true, ct);
        await store.Store.SaveSettings(renamed, ct);
        var payloads = await scenario.ReadOutboxPayloads(ct);

        // Assert
        payloads.Length.ShouldBe(3);
        payloads[0].ShouldNotContain("LogoContent", StringComparison.Ordinal);
        foreach (var payload in payloads[1..])
        {
            using var document = JsonDocument.Parse(payload);
            document.RootElement.GetProperty("LogoSha256").GetString().ShouldBe(logo.Sha256);
            document.RootElement.GetProperty("LogoContentType").GetString().ShouldBe(BrandingLogo.EncodedContentType);
            document.RootElement.GetProperty("LogoContent").GetBytesFromBase64().ShouldBe(logo.Content.ToArray());
            Encoding.UTF8.GetByteCount(payload).ShouldBeLessThanOrEqualTo(64 * 1024);
        }
    }
}
