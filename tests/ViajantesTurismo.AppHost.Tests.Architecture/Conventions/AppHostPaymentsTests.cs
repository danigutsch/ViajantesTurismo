using ViajantesTurismo.Resources;
using System.Security.Cryptography.X509Certificates;
using static ViajantesTurismo.AppHost.Tests.Architecture.Conventions.AppHostPaymentsTestsHelpers;

namespace ViajantesTurismo.AppHost.Tests.Architecture.Conventions;

[Trait(SharedKernel.Testing.TestTraitNames.AreaName, TestTraits.AppHostArea)]
public sealed class AppHostPaymentsTests : IDisposable
{
    private readonly LocalPaymentsScenario _payments = new();

    public void Dispose() => _payments.Dispose();

    [Fact]
    public async Task Run_enables_payments_with_generated_protection_material()
    {
        // Arrange
        var builder = _payments.Builder();

        // Act
        var run = await LocalPaymentsScenario.Run(builder);

        // Assert
        run.ShouldEnablePayments();
        run.Variables["Payments__BusinessTimeZone"].ShouldBe("UTC");
        Path.IsPathFullyQualified(run.KeyDirectory).ShouldBeTrue();
        Directory.Exists(run.KeyDirectory).ShouldBeTrue();
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(run.CertificatePath, null);
        certificate.HasPrivateKey.ShouldBeTrue();
        certificate.ShouldBeValidForMoreThanAYear();
    }

    [Fact]
    public async Task Run_reuses_the_generated_certificate_and_key_ring()
    {
        // Arrange
        var first = await _payments.FirstRun();
        await File.WriteAllTextAsync(Path.Combine(first.KeyDirectory, "marker.txt"), "kept", TestContext.Current.CancellationToken);
        var builder = _payments.Builder();

        // Act
        var second = await LocalPaymentsScenario.Run(builder);

        // Assert
        second.CertificatePath.ShouldBe(first.CertificatePath);
        File.Exists(Path.Combine(second.KeyDirectory, "marker.txt")).ShouldBeTrue();
        using var firstCertificate = X509CertificateLoader.LoadPkcs12FromFile(first.CertificatePath, null);
        using var secondCertificate = X509CertificateLoader.LoadPkcs12FromFile(second.CertificatePath, null);
        secondCertificate.Thumbprint.ShouldBe(firstCertificate.Thumbprint);
    }

    [Fact]
    public async Task Run_replaces_an_unusable_certificate_and_backs_up_its_unreadable_key_ring()
    {
        // Arrange
        var first = await _payments.FirstRun();
        var markerPath = Path.Combine(first.KeyDirectory, "stale-key.xml");
        await File.WriteAllTextAsync(markerPath, "stale", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(first.CertificatePath, "not a pfx", TestContext.Current.CancellationToken);
        var builder = _payments.Builder();

        // Act
        _ = await LocalPaymentsScenario.Run(builder);

        // Assert
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(first.CertificatePath, null);
        certificate.HasPrivateKey.ShouldBeTrue();
        File.Exists(markerPath).ShouldBeFalse();
        Directory.Exists(first.KeyDirectory).ShouldBeTrue();
        Directory.GetFiles(_payments.Directory, "stale-key.xml", SearchOption.AllDirectories).Length.ShouldBe(1);
    }

    [Fact]
    public async Task Run_renews_a_certificate_close_to_expiry_and_keeps_the_old_key_ring_as_a_backup()
    {
        // Arrange
        var first = await _payments.FirstRun();
        await File.WriteAllTextAsync(Path.Combine(first.KeyDirectory, "old-key.xml"), "old", TestContext.Current.CancellationToken);
        WriteCertificateValidFor(first.CertificatePath, days: 5);
        var builder = _payments.Builder();

        // Act
        _ = await LocalPaymentsScenario.Run(builder);

        // Assert
        using var certificate = X509CertificateLoader.LoadPkcs12FromFile(first.CertificatePath, null);
        certificate.ShouldBeValidForMoreThanAYear();
        File.Exists(Path.Combine(first.KeyDirectory, "old-key.xml")).ShouldBeFalse();
        Directory.GetDirectories(_payments.Directory, "keys.bak-*").Length.ShouldBe(1);
        File.Exists(Path.Combine(Directory.GetDirectories(_payments.Directory, "keys.bak-*")[0], "old-key.xml")).ShouldBeTrue();
        Directory.GetFiles(_payments.Directory, "*.tmp").ShouldBeEmpty();
    }

    [Fact]
    public async Task Configured_payments_are_left_untouched()
    {
        // Arrange
        var builder = _payments.Builder();
        builder.Configuration["Payments:Enabled"] = "false";

        // Act
        var run = await LocalPaymentsScenario.Run(builder);

        // Assert
        run.Variables.Keys.ShouldNotContain(key => key.StartsWith("Payments__", StringComparison.Ordinal));
        Directory.Exists(_payments.Directory).ShouldBeFalse();
    }

    [Fact]
    public void Publishing_never_generates_protection_material()
    {
        // Arrange
        var builder = _payments.PublishBuilder();

        // Act
        AppHostComposition.AddProductResources(builder, HostedProfile.Full);

        // Assert
        Directory.Exists(_payments.Directory).ShouldBeFalse();
    }

    [Theory]
    [InlineData(HostedProfile.Full)]
    [InlineData(HostedProfile.System)]
    [InlineData(HostedProfile.Admin)]
    public async Task Every_profile_enables_payments_in_a_run(HostedProfile profile)
    {
        // Arrange
        var builder = _payments.Builder();

        // Act
        var run = await LocalPaymentsScenario.Run(builder, profile);

        // Assert
        run.ShouldEnablePayments();
    }
}
